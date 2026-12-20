using Microsoft.Extensions.Logging;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Storage;

namespace StreamStudio.Overlay;

/// <summary>
/// Playing, previewing and stopping soundboard sounds, and waiting for overlays to confirm them.
/// </summary>
internal sealed partial class OverlayHub
{
    // A sound whose file has gone doesn't play; she is told, not left clicking a silent tile.
    private bool FileIsMissing(string mediaId)
    {
        if (_media is null || _media.GetPath(mediaId) is { } path && File.Exists(path)) return false;
        _logger.LogWarning("A sound was asked to play but its file is missing.");
        SoundFileMissing?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void PlaySound(string soundId)
    {
        var sound = FindSound(soundId);
        if (sound is null || string.IsNullOrWhiteSpace(sound.MediaId) || FileIsMissing(sound.MediaId))
        {
            return;
        }

        var volume = SoundVolume(sound);
        var message = Serialize(new { type = "sound", playId = StudioIds.New(), soundId = sound.Id, mediaId = sound.MediaId, volume, trim = sound.Trim });
        if (_stateProvider.Current.SoundsOnStream)
        {
            BroadcastToSockets(message);
            TriggerStickers(sound.Stickers);
        }
        else
        {
            BroadcastPreviewAudio(message);
        }
    }

    public void PreviewSound(string soundId)
    {
        var sound = FindSound(soundId);
        if (sound is null || string.IsNullOrWhiteSpace(sound.MediaId) || FileIsMissing(sound.MediaId))
        {
            return;
        }

        var volume = SoundVolume(sound);
        BroadcastPreviewAudio(Serialize(new { type = "sound", playId = StudioIds.New(), soundId = sound.Id, mediaId = sound.MediaId, volume, trim = sound.Trim }));
    }

    private double SoundVolume(SoundItem sound) =>
        double.IsNaN(sound.Volume) || double.IsNaN(_stateProvider.Current.MasterVolume) ? 0 : Math.Clamp(sound.Volume, 0, 2) * Math.Clamp(_stateProvider.Current.MasterVolume, 0, 1);

    public void StopAllSounds()
    {
        foreach (var pending in _pendingSounds.Values) pending.Completion.TrySetResult(false);
        var message = Serialize(new { type = "stopSounds" });
        BroadcastToSockets(message);
        BroadcastPreview(message);
        BroadcastPreviewAudio(message);
    }

    public async Task<bool> PlayAsync(string id, string mediaId, double volume, CancellationToken cancellationToken, Action? started = null)
        => await PlayAsync(id, mediaId, volume, cancellationToken, started, null).ConfigureAwait(false);

    public async Task<bool> PlayAsync(string id, string mediaId, double volume, CancellationToken cancellationToken, Action? started, SoundTrim? trim)
    {
        if (!_stateProvider.Current.SoundsOnStream || !MediaIds.IsValid(mediaId) || FileIsMissing(mediaId)) return false;
        var client = _clients.Values.Where(static client => client.Obs == true).MinBy(static client => client.Order);
        if (client is null) return false;
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = new PendingSound(client.Id, completion);
        if (!_pendingSounds.TryAdd(id, pending)) return false;
        try
        {
            if (!_clients.TryGetValue(client.Id, out var current) || !ReferenceEquals(current, client)) return false;
            var sent = client.TrySend(Serialize(new { type = "sound", playId = id, soundId = "reward", mediaId, volume = Clamp01(volume), confirm = true, trim }));
            if (!sent) return false;
            started?.Invoke();
            return await completion.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _pendingSounds.TryRemove(id, out _);
            client.TrySend(Serialize(new { type = "alertEnd", id, stopSound = true }));
        }
    }

    private void OnSoundFinished(SocketClient client, string id, bool success)
    {
        if (_pendingSounds.TryGetValue(id, out var pending) && pending.ClientId == client.Id)
            pending.Completion.TrySetResult(success);
    }

    private sealed record PendingSound(Guid ClientId, TaskCompletionSource<bool> Completion);

    private SoundItem? FindSound(string id) => _stateProvider.Current.Soundboards.SelectMany(b => b.Sounds).FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));
}

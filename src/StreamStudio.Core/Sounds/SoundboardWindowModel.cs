using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Hotkeys;
using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Presentation.Sounds;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Sounds;

/// <summary>
/// What the open pop-out soundboard shows and does. It works out what to show again only when something it shows
/// changed (her sounds, sound keys, or local video recording), and says so only when the result is different, so the
/// window only redraws then. While she's testing her keys, the window calls <see cref="Refresh"/> once a second.
/// </summary>
public sealed class SoundboardWindowModel : IDisposable, INotifyChanged
{
    private readonly IStudioService _studio;
    private readonly IStudioEvents _events;
    private readonly ISettingsService _settings;
    private readonly ISoundKeys _keys;
    private readonly IOfflineRecording _recording;
    private readonly ISoundRecorder? _recorder;
    private readonly IMediaLibrary? _media;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private SoundboardWindowView _view;
    private string? _boardId;
    private bool _disposed;

    public SoundboardWindowModel(
        IStudioService studio,
        IStudioEvents events,
        ISettingsService settings,
        ISoundKeys keys,
        IOfflineRecording recording,
        TimeProvider time,
        ILogger logger,
        ISoundRecorder? recorder = null,
        IMediaLibrary? media = null)
    {
        ArgumentNullException.ThrowIfNull(studio);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(recording);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);
        _studio = studio;
        _events = events;
        _settings = settings;
        _keys = keys;
        _recording = recording;
        _recorder = recorder;
        _media = media;
        _time = time;
        _logger = logger;
        _boardId = settings.Current.SoundboardWindow.BoardId;
        _view = Build();
        studio.Changed += OnStudioChanged;
        keys.Changed += OnKeysChanged;
        recording.Changed += OnRecordingChanged;
        if (recorder is not null) recorder.Changed += OnRecordingChanged;
    }

    public SoundboardWindowView View { get { lock (_gate) return _view; } }

    /// <summary><see cref="View"/> changed. Raised on any thread.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// She clicked a sound: it plays exactly as on the Soundboard page, where "On stream" or "Only me" says. A sound
    /// that's been deleted meanwhile doesn't play.
    /// </summary>
    public bool Play(string soundId)
    {
        if (string.IsNullOrEmpty(soundId) || !_studio.Current.Soundboards.Any(b => b.Sounds.Any(s => s.Id == soundId))) return false;
        _events.PlaySound(soundId);
        return true;
    }

    public void StopAll() => _events.StopAllSounds();

    public bool SoundRecorderOpen => _recorder?.IsOpen == true;

    /// <summary>Records a sound for the board showing, keeping its untouched capture so it can be refined later.</summary>
    public async Task<string?> RecordSoundAsync(string? groupId = null)
    {
        if (_recorder is null || _media is null) return "The sound recorder isn't available.";
        string? boardId;
        lock (_gate)
        {
            if (_disposed) return null;
            boardId = _view.BoardId;
        }
        if (boardId is null) return "Make a soundboard first.";
        var sound = await _recorder.RecordAsync().ConfigureAwait(false);
        if (sound is null) return null;
        try
        {
            var result = await _media.ImportFileAsync(sound.OriginalFilePath ?? sound.FilePath, MediaKind.Audio).ConfigureAwait(false);
            if (!result.Success) return result.Error ?? "That sound could not be added.";
            _studio.Update(StudioAreas.Soundboards, state =>
            {
                var board = state.Soundboards.FirstOrDefault(b => b.Id == boardId);
                if (board is null) return;
                var group = groupId is not null && board.Groups.Any(g => g.Id == groupId) ? groupId : null;
                board.Sounds.Add(new SoundItem
                {
                    Name = sound.Name, MediaId = result.MediaId!, OriginalFileName = sound.Name + ".wav",
                    Emoji = SoundboardWindowPresenter.DefaultEmoji, Color = SoundboardWindowPresenter.DefaultColor,
                    Volume = .8, GroupId = group, Trim = sound.Trim,
                });
            }, HistoryWords.AddedSounds(1));
            return null;
        }
        finally
        {
            sound.Discard();
        }
    }

    /// <summary>Moves a sound in the board showing in the pop-out, in one undoable studio change.</summary>
    public bool MoveSound(string soundId, string? groupId, string? beforeSoundId = null)
    {
        string? boardId;
        lock (_gate)
        {
            if (_disposed) return false;
            boardId = _view.BoardId;
        }

        if (boardId is null || !StudioActions.SoundMoveWouldChange(_studio.Current, boardId, soundId, groupId, beforeSoundId))
        {
            return false;
        }

        var sound = _studio.Current.Soundboards.First(b => b.Id == boardId).Sounds.First(s => s.Id == soundId);
        var description = sound.GroupId == groupId ? HistoryWords.ReorderedSound : HistoryWords.MovedSoundToAnotherGroup;
        var moved = false;
        _studio.Update(StudioAreas.Soundboards, state =>
        {
            moved = StudioActions.MoveSound(state, boardId, soundId, groupId, beforeSoundId);
        }, description);
        return moved;
    }

    /// <summary>Starts the local video recording, or stops the one already running.</summary>
    public Task ToggleRecordingAsync()
    {
        lock (_gate)
        {
            if (_disposed) return Task.CompletedTask;
        }

        return _recording.ToggleAsync();
    }

    /// <summary>She picked another board: it shows now, and next time the window opens.</summary>
    public void SelectBoard(string boardId)
    {
        if (string.IsNullOrEmpty(boardId) || !_studio.Current.Soundboards.Any(b => b.Id == boardId)) return;
        lock (_gate)
        {
            if (_disposed) return;
            _boardId = boardId;
        }

        Refresh();
        try
        {
            if (_settings.Current.SoundboardWindow.BoardId != boardId)
            {
                _settings.Update(s => s.SoundboardWindow.BoardId = boardId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't remember which board the soundboard window shows");
        }
    }

    /// <summary>Starts her key test, or stops it when it's on.</summary>
    public void ToggleTest()
    {
        if (_keys.State.Testing)
        {
            _keys.StopTest();
        }
        else
        {
            _keys.StartTest();
        }
    }

    /// <summary>Works out what to show again, and raises <see cref="Changed"/> when it's different. Returns whether it was.</summary>
    public bool Refresh()
    {
        lock (_gate)
        {
            if (_disposed) return false;
            var view = Build();
            if (view.Equals(_view)) return false;
            _view = view;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private SoundboardWindowView Build()
    {
        var view = SoundboardWindowPresenter.View(_studio.Current, _boardId, _keys.State, _time.GetUtcNow(), _recording.Status);
        if (_recorder is not null) view = view with { Recording = new SoundboardRecordingView("Record", "Record a sound",
            _recorder.IsOpen ? "Recorder open…" : null, false, false, false) };
        return view;
    }

    private void OnStudioChanged(object? sender, StudioChangedEventArgs e)
    {
        if (e.Area is StudioAreas.Soundboards or StudioAreas.All) Refresh();
    }

    private void OnKeysChanged(object? sender, EventArgs e) => Refresh();

    private void OnRecordingChanged(object? sender, EventArgs e) => Refresh();

    public void Dispose()
    {
        _studio.Changed -= OnStudioChanged;
        _keys.Changed -= OnKeysChanged;
        _recording.Changed -= OnRecordingChanged;
        if (_recorder is not null) _recorder.Changed -= OnRecordingChanged;
        lock (_gate) _disposed = true;
    }
}

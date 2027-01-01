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
/// changed (her sounds, sound keys, sound recorder or local video recording), and says so only when the result is
/// different, so the window only redraws then. While she's testing her keys, it calls <see cref="Refresh"/> once a second.
/// </summary>
public sealed class SoundboardWindowModel : IDisposable, INotifyChanged
{
    private readonly IStudioService _studio;
    private readonly IStudioEvents _events;
    private readonly ISettingsService _settings;
    private readonly ISoundKeys _keys;
    private readonly ISoundRecorder _recorder;
    private readonly IMediaLibrary _media;
    private readonly IOfflineRecording? _video;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, HashSet<string>> _tagFilters = new(StringComparer.Ordinal);
    private SoundboardWindowView _view;
    private string? _boardId;
    private bool _disposed;

    public SoundboardWindowModel(
        IStudioService studio,
        IStudioEvents events,
        ISettingsService settings,
        ISoundKeys keys,
        ISoundRecorder recorder,
        IMediaLibrary media,
        TimeProvider time,
        ILogger logger,
        IOfflineRecording? video = null)
    {
        ArgumentNullException.ThrowIfNull(studio);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(recorder);
        ArgumentNullException.ThrowIfNull(media);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);
        _studio = studio;
        _events = events;
        _settings = settings;
        _keys = keys;
        _recorder = recorder;
        _media = media;
        _video = video;
        _time = time;
        _logger = logger;
        _boardId = settings.Current.SoundboardWindow.BoardId;
        _view = Build();
        studio.Changed += OnStudioChanged;
        keys.Changed += OnKeysChanged;
        recorder.Changed += OnRecordingChanged;
        if (video is not null) video.Changed += OnRecordingChanged;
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

    public bool SoundRecorderOpen => _recorder.IsOpen;

    public bool CanRecordVideo => _video is not null;

    /// <summary>Starts or stops the local video recording, independently of the sound recorder.</summary>
    public Task ToggleVideoRecordingAsync()
    {
        lock (_gate)
        {
            if (_disposed || _video is null) return Task.CompletedTask;
        }

        return _video.ToggleAsync();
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

    /// <summary>Opens the sound recorder and adds what she saves to the board and group she chose, keeping its untouched capture.</summary>
    public async Task<SoundboardRecordingResult> RecordSoundAsync(string? groupId = null)
    {
        string? boardId;
        lock (_gate)
        {
            if (_disposed) return new(false);
            boardId = _view.BoardId;
        }

        if (boardId is null) return new(false, SoundboardGroups.BoardNotFound);
        using var groups = new SoundboardGroupPicker(_studio, boardId, groupId);
        var sound = await _recorder.RecordAsync(groups).ConfigureAwait(false);
        if (sound is null) return new(false);
        try
        {
            if (!_studio.Current.Soundboards.Any(b => b.Id == boardId)) return new(false, SoundboardGroups.BoardNotFound);
            var result = await _media.ImportFileAsync(sound.OriginalFilePath ?? sound.FilePath, MediaKind.Audio).ConfigureAwait(false);
            if (!result.Success) return new(false, result.Error ?? "That sound could not be added.", sound.LibraryProblem);
            var added = false;
            _studio.Update(StudioAreas.Soundboards, state =>
            {
                var board = state.Soundboards.FirstOrDefault(b => b.Id == boardId);
                if (board is null) return;
                var selected = sound.SoundboardGroupId ?? groups.GroupId;
                if (selected is not null && !board.Groups.Any(g => g.Id == selected)) selected = null;
                var item = SoundboardSounds.New(sound.Name, result.MediaId!, Path.GetFileName(sound.FilePath), board.Sounds.Count, selected);
                item.Trim = sound.Trim;
                board.Sounds.Add(item);
                added = true;
            }, HistoryWords.AddedSounds(1));
            if (!added) _media.Delete(result.MediaId);
            return new(added, added ? null : SoundboardGroups.BoardNotFound, sound.LibraryProblem);
        }
        finally
        {
            sound.Discard();
        }
    }

    /// <summary>Also available to callers that just want to open the recorder.</summary>
    public Task ToggleRecordingAsync() => RecordSoundAsync();

    public string? GroupNameProblem(string? name) =>
        SoundboardGroups.NameProblem(_studio.Current.Soundboards.FirstOrDefault(b => b.Id == View.BoardId), name);

    public (SoundGroup? Group, string? Problem) CreateGroup(string name, string? parentId = null) =>
        View.BoardId is { } boardId ? SoundboardGroups.Create(_studio, boardId, name, parentId) : (null, SoundboardGroups.BoardNotFound);

    public bool CanMoveGroup(string groupId, string? parentId, string? beforeId = null) =>
        _studio.Current.Soundboards.FirstOrDefault(b => b.Id == View.BoardId) is { } board && SoundboardGroups.CanMove(board, groupId, parentId, beforeId);

    /// <summary>Moves a group among its siblings, or into another group without making a cycle.</summary>
    public bool MoveGroup(string groupId, string? parentId, string? beforeId = null)
    {
        var boardId = View.BoardId;
        var board = _studio.Current.Soundboards.FirstOrDefault(b => b.Id == boardId);
        if (board is null || !SoundboardGroups.WouldMove(board, groupId, parentId, beforeId)) return false;
        var moved = false;
        _studio.Update(StudioAreas.Soundboards, state =>
        {
            var target = state.Soundboards.FirstOrDefault(b => b.Id == boardId);
            if (target is not null) moved = SoundboardGroups.Move(target, groupId, parentId, beforeId);
        }, HistoryWords.MovedGroup);
        return moved;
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

    /// <summary>Temporarily shows only sounds with any selected tag on the board that's open.</summary>
    public bool SetTagFilter(IEnumerable<string>? selectedKeys)
    {
        string? boardId;
        lock (_gate)
        {
            if (_disposed) return false;
            boardId = _view.BoardId;
        }

        if (boardId is null || _studio.Current.Soundboards.FirstOrDefault(b => b.Id == boardId) is not { } board) return false;
        var available = SoundTags.Choices(_studio.Current, board.Sounds)
            .SelectMany(g => g.Tags)
            .Select(t => t.Key)
            .ToHashSet(StringComparer.Ordinal);
        var selected = (selectedKeys ?? []).Where(available.Contains).ToHashSet(StringComparer.Ordinal);
        lock (_gate)
        {
            if (_disposed) return false;
            if (_tagFilters.TryGetValue(boardId, out var previous) && previous.SetEquals(selected)) return false;
            if (selected.Count == 0) _tagFilters.Remove(boardId);
            else _tagFilters[boardId] = selected;
        }

        return Refresh();
    }

    private SoundboardWindowView Build()
    {
        var state = _studio.Current;
        var board = SoundboardWindowPresenter.PickBoard(state, _boardId);
        IEnumerable<string> selected = Array.Empty<string>();
        if (board is not null && _tagFilters.TryGetValue(board.Id, out var keys))
        {
            var available = SoundTags.Choices(state, board.Sounds).SelectMany(g => g.Tags).Select(t => t.Key).ToHashSet(StringComparer.Ordinal);
            keys.IntersectWith(available);
            if (keys.Count == 0) _tagFilters.Remove(board.Id);
            else selected = keys;
        }
        return SoundboardWindowPresenter.View(state, board?.Id ?? _boardId, _keys.State, _time.GetUtcNow(), _recorder.IsOpen, _video?.Status, selected);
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
        _recorder.Changed -= OnRecordingChanged;
        if (_video is not null) _video.Changed -= OnRecordingChanged;
        lock (_gate) _disposed = true;
    }

    public sealed record SoundboardRecordingResult(bool Added, string? Problem = null, RecordingProblem? LibraryProblem = null);
}

using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.Sounds.Recorder;

/// <summary>
/// Records a sound for the page she's on (0.13.0): the small recorder window opens, she records, trims and saves, and the
/// sound comes back as a WAV file for the page to add the way it adds any sound she picks.
/// <see cref="INotifyChanged.Changed"/> is raised on any thread when the recorder window opens or closes.
/// </summary>
public interface ISoundRecorder : INotifyChanged
{
    /// <summary>The recorder window is open.</summary>
    bool IsOpen { get; }

    /// <summary>
    /// Opens the recorder and finishes when it closes: with the sound she saved (call <see cref="RecordedSound.Discard"/>
    /// when done with it), or null when she closed it without saving, it was already open (it's brought to the front), or
    /// <paramref name="cancellationToken"/> was cancelled. Throws when the window couldn't be opened.
    /// </summary>
    /// <remarks>
    /// A copy of what she saved is kept in My recordings (<see cref="IRecordingLibrary"/>) before this returns, so a sound
    /// recorded from any page can be used from every other. When that fails the sound is returned all the same, with the
    /// reason in <see cref="RecordedSound.LibraryProblem"/>.
    /// </remarks>
    Task<RecordedSound?> RecordAsync(CancellationToken cancellationToken = default);

    /// <summary>Records for a soundboard and lets her pick or make a group before saving.</summary>
    async Task<RecordedSound?> RecordAsync(SoundboardGroupPicker groups, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var sound = await RecordAsync(cancellationToken).ConfigureAwait(false);
        if (sound is not null) sound.SoundboardGroupId = groups.GroupId;
        return sound;
    }

    /// <summary>Stream Studio is quitting: the recorder closes straight away and nothing is saved.</summary>
    void CloseForQuit();
}

/// <summary>The recorder window itself, drawn by the app.</summary>
public interface IRecorderWindowHost
{
    /// <summary>
    /// Shows the window for a recording session. It can be called on any thread and returns straight away. When the window
    /// is closed from outside the session, the host calls <see cref="RecorderSession.RequestClose"/> (or
    /// <see cref="RecorderSession.Cancel"/> when it has to go).
    /// </summary>
    void Open(RecorderSession session);

    /// <summary>Closes the window. It can be called on any thread, and when no window is open it does nothing.</summary>
    void Close();

    /// <summary>Brings the window to the front, for when she asks for it while it's open.</summary>
    void BringToFront();
}

/// <summary>
/// The recorder: one window at a time, listening to the devices she chose last time. What she records is kept in a
/// temporary folder until the page has added it to her library, and a copy is kept in My recordings for good (0.14.0).
/// </summary>
public sealed class SoundRecorder : ISoundRecorder
{
    private static readonly TimeSpan LeftoverAge = TimeSpan.FromDays(1);
    private static readonly string[] LeftoverPatterns = ["*.wav", "*.mp3", "*.ogg"];

    private readonly IAudioInputFactory _factory;
    private readonly IAudioDeviceCatalog _catalog;
    private readonly IRecorderWindowHost _host;
    private readonly ISettingsService _settings;
    private readonly AppPaths _paths;
    private readonly IRecordingLibrary _library;
    private readonly TimeProvider _time;
    private readonly ILogger<SoundRecorder> _logger;
    private readonly Lock _gate = new();
    private RecorderSession? _session;
    private int _copiesPending;
    private bool _stopped;
    private bool _updateHeld;

    public SoundRecorder(
        IAudioInputFactory factory,
        IAudioDeviceCatalog catalog,
        IRecorderWindowHost host,
        ISettingsService settings,
        AppPaths paths,
        IRecordingLibrary library,
        TimeProvider time,
        ILogger<SoundRecorder> logger)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);
        _factory = factory;
        _catalog = catalog;
        _host = host;
        _settings = settings;
        _paths = paths;
        _library = library;
        _time = time;
        _logger = logger;
    }

    /// <summary>Where recordings wait to be added to her library. Each one has a folder of its own in here.</summary>
    public string RecordingsFolder => _paths.RecordingTempDir;

    public bool IsOpen
    {
        get { lock (_gate) return _session is not null; }
    }

    public event EventHandler? Changed;

    public Task<RecordedSound?> RecordAsync(CancellationToken cancellationToken = default) => OpenAsync(null, cancellationToken);

    public Task<RecordedSound?> RecordAsync(SoundboardGroupPicker groups, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(groups);
        return OpenAsync(groups, cancellationToken);
    }

    private async Task<RecordedSound?> OpenAsync(SoundboardGroupPicker? groups, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        RecorderSession? session = null;
        lock (_gate)
        {
            if (_stopped || _updateHeld)
            {
                return null;
            }

            if (_session is null)
            {
                var saved = _settings.Current.Recorder;
                session = _session = new RecorderSession(
                    _factory,
                    _catalog,
                    new RecorderSettings
                    {
                        MicrophoneId = saved.MicrophoneId,
                        SpeakersId = saved.SpeakersId,
                        UseMicrophone = saved.UseMicrophone,
                        UseSpeakers = saved.UseSpeakers,
                    },
                    RecordingsFolder,
                    _time,
                    Remember,
                    _logger,
                    groups);
            }
        }

        if (session is null)
        {
            BringToFront();
            return null;
        }

        RecordedSound? sound = null;
        var copyPending = false;
        try
        {
            try
            {
                using var registration = cancellationToken.Register(session.Cancel);
                _ = Task.Run(CleanUpOldRecordings, CancellationToken.None);
                _logger.LogInformation("Recorder opened");
                Changed?.Invoke(this, EventArgs.Empty);
                _host.Open(session);
                _ = StartAsync(session);
                sound = await session.Completion.ConfigureAwait(false);
            }
            finally
            {
                session.Dispose();
                try
                {
                    _host.Close();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Couldn't close the recorder window");
                }

                // Only now can another recording begin, so its window can't be closed by the end of this one. In the
                // same step, a saved recording is noted as still to be copied, so an update can't take hold in between.
                lock (_gate)
                {
                    if (ReferenceEquals(_session, session))
                    {
                        _session = null;
                    }

                    if (sound is not null)
                    {
                        _copiesPending++;
                        copyPending = true;
                    }
                }

                _logger.LogInformation("Recorder closed");
                Changed?.Invoke(this, EventArgs.Empty);
            }

            if (sound is not null)
            {
                if (groups is not null) sound.SoundboardGroupId = groups.GroupId;
                await KeepCopyAsync(sound).ConfigureAwait(false);
            }

            return sound;
        }
        finally
        {
            if (copyPending)
            {
                lock (_gate) _copiesPending--;
            }
        }
    }

    /// <summary>
    /// Prevents a new recording during update approval and scheduling, unless one is already open or the copy of one she
    /// just saved is still being made.
    /// </summary>
    public bool TryHoldForUpdate()
    {
        lock (_gate)
        {
            if (_stopped || _updateHeld || _session is not null || _copiesPending > 0) return false;
            _updateHeld = true;
            return true;
        }
    }

    /// <summary>Allows recording again when update approval was refused or scheduling failed.</summary>
    public void ReleaseUpdateHold()
    {
        lock (_gate) _updateHeld = false;
    }

    public void CloseForQuit()
    {
        RecorderSession? session;
        lock (_gate)
        {
            _stopped = true;
            session = _session;
        }

        if (session is null)
        {
            return;
        }

        session.Cancel();
        try
        {
            _host.Close();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't close the recorder window while quitting");
        }
    }

    private async Task StartAsync(RecorderSession session)
    {
        try
        {
            await session.StartAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The recorder couldn't start listening");
        }
    }

    private void BringToFront()
    {
        try
        {
            _host.BringToFront();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't bring the recorder window to the front");
        }
    }

    /// <summary>Remembers which devices she chose, and whether each is on, for next time.</summary>
    private void Remember(RecorderSettings choices)
    {
        var saved = _settings.Current.Recorder;
        if (saved.MicrophoneId == choices.MicrophoneId
            && saved.SpeakersId == choices.SpeakersId
            && saved.UseMicrophone == choices.UseMicrophone
            && saved.UseSpeakers == choices.UseSpeakers)
        {
            return;
        }

        _settings.Update(s => s.Recorder = choices);
    }

    /// <summary>
    /// Keeps a copy of what she saved in My recordings, so a Record button on any page can use it again. Whatever goes
    /// wrong here the sound still goes to the page as it always has: the reason is only noted on the sound, and nothing
    /// that is logged says what the sound is called.
    /// </summary>
    private async Task KeepCopyAsync(RecordedSound sound)
    {
        try
        {
            var result = await _library.AddAsync(sound.FilePath, sound.Name).ConfigureAwait(false);
            if (!result.Ok)
            {
                sound.LibraryProblem = result.Problem;
                _logger.LogWarning("A recording couldn't be kept in My recordings ({Problem}).", result.Problem);
            }
        }
        catch (Exception ex)
        {
            sound.LibraryProblem = RecordingProblem.CouldNotAccess;
            _logger.LogWarning("A recording couldn't be kept in My recordings ({Problem}).", RecordingFiles.Describe(ex));
        }
    }

    /// <summary>
    /// A recording is deleted as soon as the page has added it, so only ones left behind by Stream Studio stopping in the
    /// middle are still here after a day. Only folders this recorder made are looked at, and only their sound files
    /// (.wav, and the .mp3 and .ogg copies of sounds picked from My recordings) are removed.
    /// </summary>
    private void CleanUpOldRecordings()
    {
        try
        {
            if (!Directory.Exists(RecordingsFolder))
            {
                return;
            }

            var cutoff = _time.GetUtcNow().UtcDateTime - LeftoverAge;
            foreach (var folder in Directory.EnumerateDirectories(RecordingsFolder))
            {
                if (!IsRecordingFolderName(Path.GetFileName(folder)) || Directory.GetLastWriteTimeUtc(folder) > cutoff)
                {
                    continue;
                }

                try
                {
                    foreach (var pattern in LeftoverPatterns)
                    {
                        foreach (var file in Directory.EnumerateFiles(folder, pattern))
                        {
                            File.Delete(file);
                        }
                    }

                    Directory.Delete(folder, recursive: false);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Couldn't tidy up old recordings");
        }
    }

    internal static bool IsRecordingFolderName(string name) =>
        name.Length == 32 && name.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}

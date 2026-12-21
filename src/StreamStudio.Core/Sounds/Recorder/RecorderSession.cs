using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.Core.Audio;
using StreamStudio.Core.Common;
using StreamStudio.Core.Presentation.Recording;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Sounds.Recorder;

/// <summary>Where the recorder is: choosing what to listen to, recording, trimming what it heard, saving, or finished.</summary>
public enum RecorderPhase
{
    Ready,
    Recording,
    Review,
    Saving,
    Done,
}

/// <summary>
/// One go at recording a sound (0.13.0): listen to a microphone, the speakers or both, record up to a minute of what's
/// heard, trim it, and save it as a WAV file. It is everything the recorder window does, apart from drawing it, so the
/// window only shows <see cref="View"/> and passes on what she presses.
/// </summary>
/// <remarks>
/// Sound arrives on the devices' own threads, the window calls in on the screen's thread, and devices open in the
/// background, so everything is guarded by one lock. <see cref="Changed"/> is raised, and devices are closed, outside it
/// (closing a device waits for its thread, which may be waiting for the lock).
/// </remarks>
public sealed class RecorderSession : IDisposable, INotifyChanged
{
    private const int Rate = RecordingTimeline.Rate;
    private const long UnitsPerSecond = 10_000_000;

    // A device whose sound arrives this much later than the sound before it ended has been stalled or has lost some, so
    // its sound is put back where it belongs in time. Anything smaller is clock drift, which is left alone.
    private const int GapFrames = Rate / 10;
    private const int GlitchGapFrames = Rate / 100;

    private const int MinSaveFrames = RecorderPresenter.MinSaveMs * Rate / 1000;
    private const int ConfirmFrames = RecorderPresenter.ConfirmAfterMs * Rate / 1000;
    private const int MaxAutoReopens = 3;
    private const int MaxTypedName = 200;
    private const double LevelFallSeconds = 0.25;

    private readonly IAudioInputFactory _factory;
    private readonly IAudioDeviceCatalog _catalog;
    private readonly string _outputFolder;
    private readonly TimeProvider _time;
    private readonly Action<RecorderSettings>? _remember;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private readonly Slot _microphone;
    private readonly Slot _speakers;
    private readonly Slot[] _slots;
    private readonly TaskCompletionSource<RecordedSound?> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Runs on the saving thread just before the file is written. Tests use it to hold a save in the middle.</summary>
    internal Action? BeforeWrite { get; init; }

    private RecorderPhase _phase = RecorderPhase.Ready;
    private RecorderNotice _notice;
    private RecorderConfirm _confirm;
    private RecordingTimeline? _timeline;
    private long _startUnits;
    private long _lastTick;
    private float[] _recording = [];
    private float[] _bars = [];
    private int _barsVersion;
    private int _startFrame;
    private int _endFrame;
    private bool _silent;
    private string _name = RecordingNames.DefaultName;
    private bool _cancelAfterSave;
    private RecorderView _view;

    public RecorderSession(
        IAudioInputFactory factory,
        IAudioDeviceCatalog catalog,
        RecorderSettings settings,
        string outputFolder,
        TimeProvider time,
        Action<RecorderSettings>? remember = null,
        ILogger? logger = null,
        SoundboardGroupPicker? soundboardGroups = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputFolder);
        ArgumentNullException.ThrowIfNull(time);
        _factory = factory;
        _catalog = catalog;
        _outputFolder = outputFolder;
        _time = time;
        _remember = remember;
        _logger = logger ?? NullLogger.Instance;
        SoundboardGroups = soundboardGroups;
        _microphone = new Slot(RecorderSource.Microphone, settings.UseMicrophone, settings.MicrophoneId);
        _speakers = new Slot(RecorderSource.Speakers, settings.UseSpeakers, settings.SpeakersId);
        _slots = [_microphone, _speakers];
        _lastTick = time.GetTimestamp();
        _view = RecorderPresenter.View(SnapshotLocked());
    }

    /// <summary>Raised when what the window shows changed. It can be raised on any thread.</summary>
    public event EventHandler? Changed;

    public RecorderPhase Phase
    {
        get { lock (_gate) return _phase; }
    }

    /// <summary>What the window shows right now.</summary>
    public RecorderView View
    {
        get { lock (_gate) return _view; }
    }

    public SoundboardGroupPicker? SoundboardGroups { get; }

    /// <summary>
    /// Finishes with the sound she saved, or null when she closed the recorder without saving (or it was told to close).
    /// </summary>
    public Task<RecordedSound?> Completion => _completion.Task;

    /// <summary>Looks at which devices there are and starts listening to the ones that are on. It returns once each has opened or failed to.</summary>
    public async Task StartAsync()
    {
        await RefreshDevicesAsync().ConfigureAwait(false);
        await Task.WhenAll(OpenSlotAsync(_microphone), OpenSlotAsync(_speakers)).ConfigureAwait(false);
    }

    /// <summary>
    /// Looks at which devices there are right now, for the lists to pick from. A device that was picked and is gone is
    /// replaced by the one Windows uses (and picked again when it's back).
    /// </summary>
    public async Task RefreshDevicesAsync()
    {
        IReadOnlyList<AudioDeviceInfo> microphones;
        IReadOnlyList<AudioDeviceInfo> speakers;
        try
        {
            (microphones, speakers) = await Task.Run(() => (_catalog.Microphones(), _catalog.Speakers())).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't list the audio devices");
            return;
        }

        var reopen = new List<Slot>(2);
        lock (_gate)
        {
            if (_phase == RecorderPhase.Done)
            {
                return;
            }

            _microphone.Devices = microphones;
            _speakers.Devices = speakers;
            foreach (var slot in _slots)
            {
                if (UseAvailableDeviceLocked(slot))
                {
                    reopen.Add(slot);
                }
            }
        }

        Publish();
        foreach (var slot in reopen)
        {
            await OpenSlotAsync(slot).ConfigureAwait(false);
        }
    }

    /// <summary>Turns listening to the microphone or the speakers on or off. It only works before recording starts.</summary>
    public async Task SetEnabledAsync(RecorderSource source, bool on)
    {
        var slot = SlotOf(source);
        IAudioInput? closing = null;
        RecorderSettings remembered;
        lock (_gate)
        {
            if (_phase != RecorderPhase.Ready || slot.On == on)
            {
                return;
            }

            slot.On = on;
            slot.AutoReopens = 0;
            if (!on)
            {
                closing = ForgetInputLocked(slot);
                slot.Problem = null;
            }

            remembered = RememberedLocked();
        }

        DisposeInput(closing);
        Remember(remembered);
        Publish();
        if (on)
        {
            await OpenSlotAsync(slot).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Picks the device to listen to, or null for the one Windows uses. It only works before recording starts, and for a
    /// device that was listed.
    /// </summary>
    public async Task SelectDeviceAsync(RecorderSource source, string? deviceId)
    {
        var slot = SlotOf(source);
        bool reopen;
        RecorderSettings remembered;
        lock (_gate)
        {
            if (_phase != RecorderPhase.Ready
                || (deviceId is not null && !slot.Devices.Any(d => d.Id == deviceId))
                || (deviceId == slot.PreferredId && deviceId == slot.ActiveId))
            {
                return;
            }

            slot.PreferredId = deviceId;
            reopen = slot.On && (deviceId != slot.ActiveId || slot.Input is null);
            slot.ActiveId = deviceId;
            slot.AutoReopens = 0;
            remembered = RememberedLocked();
        }

        Remember(remembered);
        if (reopen)
        {
            await OpenSlotAsync(slot).ConfigureAwait(false);
        }
        else
        {
            Publish();
        }
    }

    /// <summary>Tries again to listen to a device that couldn't be listened to.</summary>
    public async Task RetryAsync(RecorderSource source)
    {
        var slot = SlotOf(source);
        lock (_gate)
        {
            if (_phase != RecorderPhase.Ready || !slot.On || slot.Input is not null || slot.Opening)
            {
                return;
            }

            slot.AutoReopens = 0;
        }

        await RefreshDevicesAsync().ConfigureAwait(false);
        await OpenSlotAsync(slot).ConfigureAwait(false);
    }

    /// <summary>Starts recording. Nothing happens unless a device that's on is being listened to.</summary>
    public void Record()
    {
        lock (_gate)
        {
            if (_phase != RecorderPhase.Ready || _slots.All(s => s.Input is null))
            {
                return;
            }

            _startUnits = ToUnits(_time.GetTimestamp());
            _timeline = new RecordingTimeline();
            _notice = RecorderNotice.None;
            foreach (var slot in _slots)
            {
                slot.Anchored = false;
            }

            _phase = RecorderPhase.Recording;
        }

        Publish();
    }

    /// <summary>Stops recording and shows what was heard, to trim and save.</summary>
    public void Stop() => StopRecording(null);

    /// <summary>
    /// Called by the window every so often (about every 50 milliseconds): the level bars fall back, the time moves on,
    /// and a recording that has reached the longest allowed stops.
    /// </summary>
    public void Tick()
    {
        var limit = false;
        lock (_gate)
        {
            if (_phase == RecorderPhase.Done)
            {
                return;
            }

            var now = _time.GetTimestamp();
            var seconds = Math.Max(0, _time.GetElapsedTime(_lastTick, now).TotalSeconds);
            _lastTick = now;
            var keep = (float)Math.Exp(-seconds / LevelFallSeconds);
            foreach (var slot in _slots)
            {
                slot.Shown = slot.Peak;
                slot.Peak = slot.Peak * keep < 0.001f ? 0f : slot.Peak * keep;
            }

            limit = _phase == RecorderPhase.Recording && ElapsedFramesLocked() >= RecordingTimeline.MaxFrames;
        }

        if (limit)
        {
            StopRecording(RecorderNotice.StoppedAtLimit);
        }
        else
        {
            Publish();
        }
    }

    /// <summary>Moves where the saved sound starts, in milliseconds from the start of what was recorded.</summary>
    public void SetStart(int milliseconds)
    {
        lock (_gate)
        {
            if (_phase != RecorderPhase.Review)
            {
                return;
            }

            var wanted = (long)Math.Max(0, milliseconds) * Rate / 1000;
            _startFrame = (int)Math.Clamp(wanted, 0, Math.Max(0, _endFrame - MinSaveFrames));
            DropTrimmedNoticeLocked();
        }

        Publish();
    }

    /// <summary>Moves where the saved sound ends, in milliseconds from the start of what was recorded.</summary>
    public void SetEnd(int milliseconds)
    {
        lock (_gate)
        {
            if (_phase != RecorderPhase.Review)
            {
                return;
            }

            var total = _recording.Length / 2;
            var wanted = milliseconds >= LengthMsLocked() ? total : (long)Math.Max(0, milliseconds) * Rate / 1000;
            _endFrame = (int)Math.Clamp(wanted, Math.Min(total, _startFrame + MinSaveFrames), total);
            DropTrimmedNoticeLocked();
        }

        Publish();
    }

    /// <summary>What she calls the sound. It's made safe to use as a file name when it's saved.</summary>
    public void SetName(string? name)
    {
        name ??= string.Empty;
        if (name.Length > MaxTypedName)
        {
            name = name[..(char.IsHighSurrogate(name[MaxTypedName - 1]) ? MaxTypedName - 1 : MaxTypedName)];
        }

        lock (_gate)
        {
            if (_phase != RecorderPhase.Review)
            {
                return;
            }

            _name = name;
        }

        Publish();
    }

    /// <summary>The part she's keeping as a WAV file, to listen to before saving, or null when there's nothing to keep.</summary>
    public byte[]? RenderPreview()
    {
        float[] recording;
        int start;
        int end;
        lock (_gate)
        {
            if (!CanSaveLocked())
            {
                return null;
            }

            (recording, start, end) = (_recording, _startFrame, _endFrame);
        }

        return WavFile.Render(recording, start, end, WavFile.GainFor(recording));
    }

    /// <summary>
    /// Saves the part she's keeping as a WAV file in a folder of its own. <see cref="Completion"/> finishes with it. If it
    /// can't be saved, she's back at the recording with a message.
    /// </summary>
    public async Task SaveAsync()
    {
        float[] recording;
        int start;
        int end;
        string name;
        lock (_gate)
        {
            if (!CanSaveLocked())
            {
                return;
            }

            _phase = RecorderPhase.Saving;
            _confirm = RecorderConfirm.None;
            _notice = RecorderNotice.None;
            (recording, start, end, name) = (_recording, _startFrame, _endFrame, RecordingNames.Sanitize(_name));
        }

        Publish();
        (string Folder, string FilePath, string? OriginalFilePath) saved;
        try
        {
            saved = await Task.Run(() => WriteFile(recording, start, end, name)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't save the recorded sound");
            bool cancelled;
            lock (_gate)
            {
                cancelled = _cancelAfterSave;
                _phase = cancelled ? RecorderPhase.Done : RecorderPhase.Review;
                _notice = RecorderNotice.SaveFailed;
                if (cancelled)
                {
                    _recording = [];
                }
            }

            Publish();
            if (cancelled)
            {
                _completion.TrySetResult(null);
            }

            return;
        }

        var sound = new RecordedSound(saved.FilePath, name, saved.Folder)
        {
            OriginalFilePath = saved.OriginalFilePath,
            Trim = saved.OriginalFilePath is null ? null : new SoundTrim
            {
                StartSeconds = (double)start / Rate,
                EndSeconds = end == recording.Length / 2 ? null : (double)end / Rate,
            },
        };
        bool discard;
        lock (_gate)
        {
            discard = _cancelAfterSave;
            _phase = RecorderPhase.Done;
            _recording = [];
        }

        if (discard)
        {
            sound.Discard();
        }

        Publish();
        _completion.TrySetResult(discard ? null : sound);
    }

    /// <summary>
    /// She wants to leave (the close button, Escape or Discard). A recording of a second or more asks first; closing
    /// while saving waits for the save. Returns true when the recorder closed.
    /// </summary>
    public bool RequestClose()
    {
        var ask = false;
        lock (_gate)
        {
            switch (_phase)
            {
                case RecorderPhase.Done:
                    return true;
                case RecorderPhase.Saving:
                    return false;
            }

            if (_confirm != RecorderConfirm.None)
            {
                return false;
            }

            if (NeedsConfirmLocked())
            {
                _confirm = RecorderConfirm.Close;
                ask = true;
            }
        }

        if (ask)
        {
            Publish();
            return false;
        }

        Cancel();
        return true;
    }

    /// <summary>She wants to record again. A recording of a second or more asks first.</summary>
    public Task RecordAgainAsync()
    {
        var ask = false;
        lock (_gate)
        {
            if (_phase != RecorderPhase.Review || _confirm != RecorderConfirm.None)
            {
                return Task.CompletedTask;
            }

            if (NeedsConfirmLocked())
            {
                _confirm = RecorderConfirm.RecordAgain;
                ask = true;
            }
        }

        if (ask)
        {
            Publish();
            return Task.CompletedTask;
        }

        return StartOverAsync();
    }

    /// <summary>She's sure: what she was asked about goes ahead (closing, or recording again).</summary>
    public Task ConfirmDiscardAsync()
    {
        RecorderConfirm action;
        lock (_gate)
        {
            action = _confirm;
            _confirm = RecorderConfirm.None;
        }

        switch (action)
        {
            case RecorderConfirm.Close:
                Cancel();
                return Task.CompletedTask;
            case RecorderConfirm.RecordAgain:
                return StartOverAsync();
            default:
                return Task.CompletedTask;
        }
    }

    /// <summary>She changed her mind about throwing the recording away.</summary>
    public void KeepRecording()
    {
        lock (_gate)
        {
            if (_confirm == RecorderConfirm.None)
            {
                return;
            }

            _confirm = RecorderConfirm.None;
        }

        Publish();
    }

    /// <summary>Closes the recorder without saving, whatever it was doing. A save in progress finishes first, and its file is thrown away.</summary>
    public void Cancel()
    {
        List<IAudioInput> inputs;
        lock (_gate)
        {
            if (_phase == RecorderPhase.Done)
            {
                return;
            }

            if (_phase == RecorderPhase.Saving)
            {
                _cancelAfterSave = true;
                return;
            }

            _phase = RecorderPhase.Done;
            _confirm = RecorderConfirm.None;
            _timeline = null;
            _recording = [];
            inputs = TakeInputsLocked();
        }

        foreach (var input in inputs)
        {
            DisposeInput(input);
        }

        Publish();
        _completion.TrySetResult(null);
    }

    public void Dispose() => Cancel();

    private void StopRecording(RecorderNotice? why)
    {
        List<IAudioInput> inputs;
        lock (_gate)
        {
            if (_phase != RecorderPhase.Recording)
            {
                return;
            }

            _recording = _timeline!.Finish(ElapsedFramesLocked());
            _timeline = null;
            EnterReviewLocked(why);
            inputs = TakeInputsLocked();
        }

        foreach (var input in inputs)
        {
            DisposeInput(input);
        }

        Publish();
    }

    private async Task StartOverAsync()
    {
        lock (_gate)
        {
            if (_phase != RecorderPhase.Review)
            {
                return;
            }

            _recording = [];
            _bars = [];
            _barsVersion++;
            _silent = false;
            _startFrame = 0;
            _endFrame = 0;
            _name = RecordingNames.DefaultName;
            _notice = RecorderNotice.None;
            _confirm = RecorderConfirm.None;
            _phase = RecorderPhase.Ready;
            foreach (var slot in _slots)
            {
                slot.AutoReopens = 0;
            }
        }

        Publish();
        await Task.WhenAll(OpenSlotAsync(_microphone), OpenSlotAsync(_speakers)).ConfigureAwait(false);
    }

    private void EnterReviewLocked(RecorderNotice? why)
    {
        var frames = _recording.Length / 2;
        _bars = Waveform.Build(_recording);
        _barsVersion++;
        _silent = Waveform.Peak(_recording) < TrimSuggestion.Threshold;
        _startFrame = 0;
        _endFrame = frames;
        var trimmed = false;
        if (!_silent && TrimSuggestion.TryFind(_recording, out var start, out var end))
        {
            _startFrame = start;
            _endFrame = end;
            trimmed = start > 0 || end < frames;
        }

        _name = RecordingNames.DefaultName;
        _confirm = RecorderConfirm.None;
        _phase = RecorderPhase.Review;
        _notice = _silent
            ? RecorderNotice.Silent
            : frames < MinSaveFrames
                ? RecorderNotice.TooShort
                : why ?? (trimmed ? RecorderNotice.Trimmed : RecorderNotice.None);
    }

    private (string Folder, string FilePath, string? OriginalFilePath) WriteFile(float[] recording, int start, int end, string name)
    {
        BeforeWrite?.Invoke();
        var folder = Path.Combine(_outputFolder, Guid.NewGuid().ToString("N"));
        var filePath = Path.Combine(folder, name + ".wav");
        var original = start == 0 && end == recording.Length / 2 ? null : Path.Combine(folder, "original.wav");
        if (original is not null && string.Equals(filePath, original, StringComparison.OrdinalIgnoreCase))
            original = Path.Combine(folder, "original-capture.wav");
        try
        {
            Directory.CreateDirectory(folder);
            // The soundboard imports the full capture, so even discarded peaks must set the same gain for both files and the preview.
            var gain = WavFile.GainFor(recording);
            using var file = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            WavFile.Write(file, recording, start, end, gain);
            if (original is not null)
            {
                using var untouched = new FileStream(original, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                WavFile.Write(untouched, recording, 0, recording.Length / 2, gain);
            }
        }
        catch
        {
            new RecordedSound(filePath, name, folder) { OriginalFilePath = original }.Discard();
            throw;
        }

        return (folder, filePath, original);
    }

    /// <summary>Opens the device a source is set to, and starts listening to it. Whatever it was listening to before is closed.</summary>
    private async Task OpenSlotAsync(Slot slot)
    {
        int generation;
        string? deviceId;
        IAudioInput? previous;
        lock (_gate)
        {
            if (_phase is not (RecorderPhase.Ready or RecorderPhase.Recording) || !slot.On)
            {
                return;
            }

            previous = ForgetInputLocked(slot);
            generation = ++slot.Generation;
            deviceId = slot.ActiveId;
            slot.Opening = true;
            slot.Problem = null;
        }

        DisposeInput(previous);
        Publish();

        IAudioInput? input = null;
        AudioInputProblem? problem = null;
        try
        {
            input = await Task.Run(() => _factory.Open(slot.Source, deviceId)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            problem = ProblemOf(ex);
            if (ex is AudioInputException)
            {
                _logger.LogInformation("The recorder couldn't listen to the {Source}: {Problem}", slot.Source, problem);
            }
            else
            {
                _logger.LogWarning(ex, "The recorder couldn't listen to the {Source}", slot.Source);
            }
        }

        AudioResampler? resampler = null;
        if (input is not null)
        {
            if (input.Format.IsSupported)
            {
                resampler = new AudioResampler(input.Format.SampleRate);
            }
            else
            {
                DisposeInput(input);
                input = null;
                problem = AudioInputProblem.Failed;
                _logger.LogWarning("The recorder couldn't use the {Source}'s sound format", slot.Source);
            }
        }

        IAudioInput? unused = null;
        var started = false;
        lock (_gate)
        {
            var current = generation == slot.Generation;
            if (current)
            {
                slot.Opening = false;
            }

            if (!current || !slot.On || _phase is not (RecorderPhase.Ready or RecorderPhase.Recording))
            {
                unused = input;
            }
            else if (input is null)
            {
                slot.Problem = problem;
            }
            else
            {
                slot.Input = input;
                slot.Format = input.Format;
                slot.Resampler = resampler;
                slot.Anchored = false;
                Attach(slot, input);
                started = true;
            }
        }

        DisposeInput(unused);
        if (started)
        {
            try
            {
                input!.Start();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "The recorder couldn't start listening to the {Source}", slot.Source);
                var ours = false;
                lock (_gate)
                {
                    if (ReferenceEquals(slot.Input, input))
                    {
                        ours = true;
                        ForgetInputLocked(slot);
                        slot.Problem = ProblemOf(ex);
                    }
                }

                if (ours)
                {
                    DisposeInput(input);
                }
            }
        }

        Publish();
    }

    private void Attach(Slot slot, IAudioInput input)
    {
        input.Packet += (data, timestamp, silent, discontinuity) => OnPacket(slot, input, data, timestamp, silent, discontinuity);
        input.Stopped += (_, why) => OnStopped(slot, input, why);
    }

    /// <summary>Sound from a device, on its own thread. It must never throw (that would end the program).</summary>
    private void OnPacket(Slot slot, IAudioInput input, ReadOnlySpan<byte> data, long timestamp, bool silent, bool discontinuity)
    {
        try
        {
            lock (_gate)
            {
                if (!ReferenceEquals(slot.Input, input))
                {
                    return;
                }

                var frames = AudioConverter.FrameCount(slot.Format, data.Length);
                if (frames == 0)
                {
                    return;
                }

                if (slot.Scratch.Length < frames * 2)
                {
                    slot.Scratch = new float[frames * 2];
                }

                var stereo = slot.Scratch.AsSpan(0, frames * 2);
                if (silent)
                {
                    stereo.Clear();
                }
                else
                {
                    AudioConverter.ToStereo(slot.Format, data, stereo);
                }

                var peak = Waveform.Peak(stereo);
                if (peak > slot.Peak)
                {
                    slot.Peak = peak;
                }

                if (_phase != RecorderPhase.Recording)
                {
                    return;
                }

                var at = (timestamp - _startUnits) * Rate / UnitsPerSecond;
                if (!slot.Anchored)
                {
                    slot.Anchored = true;
                    slot.AnchorFrame = at;
                    slot.InFrames = 0;
                    slot.OutFrames = 0;
                    slot.Resampler!.Reset();
                }
                else if (at - (slot.AnchorFrame + slot.InFrames * Rate / slot.Format.SampleRate) > (discontinuity ? GlitchGapFrames : GapFrames))
                {
                    slot.AnchorFrame = at;
                    slot.InFrames = 0;
                    slot.OutFrames = 0;
                    slot.Resampler!.Reset();
                }

                var converted = slot.Resampler!.Process(stereo);
                if (!silent)
                {
                    _timeline!.Mix(slot.AnchorFrame + slot.OutFrames, converted);
                }

                slot.OutFrames += converted.Length / 2;
                slot.InFrames += frames;
            }
        }
        catch (Exception ex)
        {
            if (!slot.LoggedPacketError)
            {
                slot.LoggedPacketError = true;
                _logger.LogWarning(ex, "The recorder couldn't read some sound from the {Source}", slot.Source);
            }
        }
    }

    /// <summary>A device stopped by itself (unplugged, say), on its own thread.</summary>
    private void OnStopped(Slot slot, IAudioInput input, AudioInputProblem? why)
    {
        var stopRecording = false;
        var reopen = false;
        lock (_gate)
        {
            if (!ReferenceEquals(slot.Input, input) || _phase == RecorderPhase.Done)
            {
                return;
            }

            ForgetInputLocked(slot);
            slot.Problem = why ?? AudioInputProblem.Lost;
            if (_phase == RecorderPhase.Recording && _slots.All(s => s.Input is null))
            {
                stopRecording = true;
            }
            else if (_phase == RecorderPhase.Ready && slot.On && slot.AutoReopens < MaxAutoReopens)
            {
                slot.AutoReopens++;
                reopen = true;
            }
        }

        _logger.LogInformation("The recorder lost the {Source}", slot.Source);
        Publish();

        // This is the device's own thread, which closing the device waits for, so closing and the rest are done elsewhere.
        _ = Task.Run(async () =>
        {
            DisposeInput(input);
            if (stopRecording)
            {
                StopRecording(RecorderNotice.DevicesLost);
            }
            else
            {
                await RefreshDevicesAsync().ConfigureAwait(false);
                if (reopen)
                {
                    await OpenSlotAsync(slot).ConfigureAwait(false);
                }
            }
        });
    }

    /// <summary>
    /// Works out which device a source uses from the devices there are: the one she picked when it's there, else the one
    /// Windows uses. True when that changed what it should be listening to.
    /// </summary>
    private bool UseAvailableDeviceLocked(Slot slot)
    {
        var there = slot.PreferredId is null || slot.Devices.Any(d => d.Id == slot.PreferredId);
        var device = there ? slot.PreferredId : null;
        var changed = device != slot.ActiveId;
        slot.ActiveId = device;
        return changed && _phase == RecorderPhase.Ready && slot.On && !slot.Opening;
    }

    /// <summary>Lets go of a source's device, for the caller to close (outside the lock).</summary>
    private static IAudioInput? ForgetInputLocked(Slot slot)
    {
        var input = slot.Input;
        slot.Generation++;
        slot.Input = null;
        slot.Opening = false;
        slot.Anchored = false;
        slot.Peak = 0;
        slot.Shown = 0;
        return input;
    }

    private List<IAudioInput> TakeInputsLocked()
    {
        var inputs = new List<IAudioInput>(2);
        foreach (var slot in _slots)
        {
            if (ForgetInputLocked(slot) is { } input)
            {
                inputs.Add(input);
            }
        }

        return inputs;
    }

    private void DisposeInput(IAudioInput? input)
    {
        try
        {
            input?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't close an audio device");
        }
    }

    private static AudioInputProblem ProblemOf(Exception ex) =>
        ex is AudioInputException audio ? audio.Problem : AudioInputProblem.Failed;

    private Slot SlotOf(RecorderSource source) => source == RecorderSource.Microphone ? _microphone : _speakers;

    private RecorderSettings RememberedLocked() => new()
    {
        MicrophoneId = _microphone.PreferredId,
        SpeakersId = _speakers.PreferredId,
        UseMicrophone = _microphone.On,
        UseSpeakers = _speakers.On,
    };

    private void Remember(RecorderSettings settings)
    {
        if (_remember is null)
        {
            return;
        }

        try
        {
            _remember(settings);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't remember the recorder's devices");
        }
    }

    private bool CanSaveLocked() => _phase == RecorderPhase.Review && !_silent && _endFrame - _startFrame >= MinSaveFrames;

    private bool NeedsConfirmLocked() => _phase switch
    {
        RecorderPhase.Recording => ElapsedFramesLocked() >= ConfirmFrames,
        RecorderPhase.Review => !_silent && _recording.Length / 2 >= ConfirmFrames,
        _ => false,
    };

    private void DropTrimmedNoticeLocked()
    {
        if (_notice == RecorderNotice.Trimmed)
        {
            _notice = RecorderNotice.None;
        }
    }

    private int ElapsedFramesLocked()
    {
        var frames = (ToUnits(_time.GetTimestamp()) - _startUnits) * Rate / UnitsPerSecond;
        return (int)Math.Clamp(frames, 0, _timeline?.CapFrames ?? RecordingTimeline.MaxFrames);
    }

    private int LengthMsLocked() => (int)((long)(_recording.Length / 2) * 1000 / Rate);

    /// <summary>The clock's own reading (<see cref="TimeProvider.GetTimestamp"/>) in tenths of a microsecond, the unit devices stamp their sound in.</summary>
    private long ToUnits(long timestamp) => (long)((Int128)timestamp * UnitsPerSecond / _time.TimestampFrequency);

    private RecorderState SnapshotLocked()
    {
        var elapsedMs = _phase == RecorderPhase.Recording ? (int)((long)ElapsedFramesLocked() * 1000 / Rate) : 0;
        return new RecorderState(
            _phase,
            StateOf(_microphone),
            StateOf(_speakers),
            elapsedMs,
            _bars,
            _barsVersion,
            LengthMsLocked(),
            (int)((long)_startFrame * 1000 / Rate),
            (int)((long)_endFrame * 1000 / Rate),
            _name,
            CanSaveLocked(),
            _notice,
            _confirm);
    }

    private static RecorderSourceState StateOf(Slot slot) =>
        new(slot.Source, slot.On, slot.Opening, slot.Input is not null, slot.Devices, slot.ActiveId, slot.Shown, slot.Problem);

    /// <summary>Raises <see cref="Changed"/> when what the window shows is different from last time.</summary>
    private void Publish()
    {
        lock (_gate)
        {
            var next = RecorderPresenter.View(SnapshotLocked());
            if (next.Equals(_view))
            {
                return;
            }

            _view = next;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>One source, the microphone or the speakers: what it's set to and what it's listening to now. Everything in it is guarded by the session's lock.</summary>
    private sealed class Slot(RecorderSource source, bool on, string? deviceId)
    {
        public RecorderSource Source { get; } = source;

        public bool On { get; set; } = on;

        /// <summary>What she picked (null for the device Windows uses). It's kept even when that device is gone, so it's used again when it's back.</summary>
        public string? PreferredId { get; set; } = deviceId;

        /// <summary>What it listens to: what she picked when it's there, else null for the device Windows uses.</summary>
        public string? ActiveId { get; set; } = deviceId;

        public IReadOnlyList<AudioDeviceInfo> Devices { get; set; } = [];

        /// <summary>Goes up each time the device is closed or changed, so a device that finishes opening late can tell it's no longer wanted.</summary>
        public int Generation { get; set; }

        /// <summary>True from the start for a source that's on, so the window says it's getting ready instead of showing nothing while the devices are looked up.</summary>
        public bool Opening { get; set; } = on;

        public IAudioInput? Input { get; set; }

        public AudioInputProblem? Problem { get; set; }

        public CaptureFormat Format { get; set; }

        public AudioResampler? Resampler { get; set; }

        public float[] Scratch { get; set; } = new float[2048];

        /// <summary>The loudest sound since the level bar last looked; it falls back a little each time it does.</summary>
        public float Peak { get; set; }

        public float Shown { get; set; }

        public bool Anchored { get; set; }

        /// <summary>Where, in the recording, the sound since the last gap began (in frames from the start; it can be before it).</summary>
        public long AnchorFrame { get; set; }

        public long InFrames { get; set; }

        public long OutFrames { get; set; }

        public int AutoReopens { get; set; }

        public bool LoggedPacketError { get; set; }
    }
}

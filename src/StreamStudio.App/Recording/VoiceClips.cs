using System.Runtime.InteropServices;
using System.Speech.Recognition;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Common;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Settings;

namespace StreamStudio.App.Recording;

public sealed record VoiceClipStatus(bool Listening = false, string? Problem = null);

public interface IVoiceClips : INotifyChanged
{
    VoiceClipStatus Status { get; }
}

internal sealed class VoiceClips(ISettingsService settings, IStreamRecording recording, ILogger<VoiceClips> logger)
    : BackgroundService, IVoiceClips
{
    private readonly Channel<bool> _updates = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
    private readonly Channel<bool> _triggers = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private volatile SpeechRecognitionEngine? _speech;
    private VoiceClipStatus _status = new();
    private bool _failed;
    private volatile bool _recognitionLost;
    private volatile string? _clipProblem;
    private string? _configuredPhrase;
    private string? _listeningPhrase;
    private int _pendingClip;

    public VoiceClipStatus Status => Volatile.Read(ref _status);
    public event EventHandler? Changed;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        settings.Changed += OnChanged;
        recording.Changed += OnChanged;
        _updates.Writer.TryWrite(true);
        try { await Task.WhenAll(ListenAsync(stoppingToken), ClipAsync(stoppingToken)).ConfigureAwait(false); }
        finally
        {
            settings.Changed -= OnChanged;
            recording.Changed -= OnChanged;
            StopListening();
        }
    }

    private void OnChanged(object? sender, EventArgs e) => _updates.Writer.TryWrite(true);

    private async Task ListenAsync(CancellationToken ct)
    {
        await foreach (var _ in _updates.Reader.ReadAllAsync(ct).ConfigureAwait(false))
        {
            var wanted = settings.Current.StreamRecording.VoiceClips
                && recording.Status.Phase == StreamRecordingPhase.Recording;
            var phrase = StreamRecordingSettings.VoiceClipPhraseOrDefault(settings.Current.StreamRecording.VoiceClipPhrase);
            if (!wanted)
            {
                StopListening();
                _configuredPhrase = null;
                _failed = false;
                _recognitionLost = false;
                _clipProblem = null;
                Set(new());
                continue;
            }
            if (!string.Equals(_configuredPhrase, phrase, StringComparison.OrdinalIgnoreCase))
            {
                StopListening();
                _configuredPhrase = phrase;
                _failed = false;
                _recognitionLost = false;
                _clipProblem = null;
            }
            if (_recognitionLost)
            {
                StopListening();
                _failed = true;
                Set(new(false, "Voice clipping stopped. Check your microphone, then turn voice clipping off and on to try again. The clip button still works."));
                continue;
            }
            if (_speech is not null)
            {
                Set(new(true, _clipProblem));
                continue;
            }
            if (_failed) continue;
            try
            {
                var recognizer = SpeechRecognitionEngine.InstalledRecognizers()
                    .FirstOrDefault(r => r.Culture.Name == "en-US")
                    ?? SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == "en");
                if (recognizer is null)
                    throw new InvalidOperationException("No English speech recognizer is installed.");
                _speech = new SpeechRecognitionEngine(recognizer);
                var grammar = new GrammarBuilder(phrase) { Culture = recognizer.Culture };
                _speech.LoadGrammar(new Grammar(grammar));
                _speech.SetInputToDefaultAudioDevice();
                _speech.SpeechRecognized += OnRecognized;
                _speech.RecognizeCompleted += OnRecognitionEnded;
                _listeningPhrase = phrase;
                _speech.RecognizeAsync(RecognizeMode.Multiple);
                Set(new(true));
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or COMException or PlatformNotSupportedException)
            {
                StopListening();
                _failed = true;
                logger.LogWarning(ex, "Local clip voice recognition could not start");
                Set(new(false, "Voice clipping could not start. Check your default microphone and install English speech recognition in Windows Settings. The clip button still works."));
            }
        }
    }

    private void OnRecognized(object? sender, SpeechRecognizedEventArgs e)
    {
        if (!Status.Listening || !settings.Current.StreamRecording.VoiceClips || recording.Status.MakingClip
            || !ClipPhrase.Matches(e.Result.Text, _listeningPhrase, e.Result.Confidence)
            || Interlocked.CompareExchange(ref _pendingClip, 1, 0) != 0) return;
        _triggers.Writer.TryWrite(true);
    }

    private void OnRecognitionEnded(object? sender, RecognizeCompletedEventArgs e)
    {
        if (!ReferenceEquals(sender, _speech)) return;
        _recognitionLost = true;
        logger.LogWarning("Local voice clipping ended: {Detail}", e.Error?.Message ?? "Recognition stopped.");
        _updates.Writer.TryWrite(true);
    }

    private async Task ClipAsync(CancellationToken ct)
    {
        await foreach (var _ in _triggers.Reader.ReadAllAsync(ct).ConfigureAwait(false))
        {
            try
            {
                if (!settings.Current.StreamRecording.VoiceClips) continue;
                var result = await recording.ClipAsync(ct).ConfigureAwait(false);
                _clipProblem = result.Problem;
                _updates.Writer.TryWrite(true);
            }
            finally { Interlocked.Exchange(ref _pendingClip, 0); }
        }
    }

    private void StopListening()
    {
        if (_speech is not { } speech) return;
        _speech = null;
        speech.SpeechRecognized -= OnRecognized;
        speech.RecognizeCompleted -= OnRecognitionEnded;
        speech.Dispose();
        _listeningPhrase = null;
    }

    private void Set(VoiceClipStatus status)
    {
        if (status == Status) return;
        Volatile.Write(ref _status, status);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

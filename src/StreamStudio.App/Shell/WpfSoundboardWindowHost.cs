using Microsoft.Extensions.Logging;
using StreamStudio.App.Shell.Windows;
using StreamStudio.Core.Hotkeys;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Sounds;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.App.Shell;

/// <summary>
/// Shows and hides the pop-out soundboard (<see cref="GameSoundboardWindow"/>) as <see cref="SoundboardWindowController"/>
/// asks, on the UI thread. Each time it opens, it gets its own <see cref="SoundboardWindowModel"/>, which stops listening
/// when it closes.
/// </summary>
internal sealed class WpfSoundboardWindowHost(
    IStudioService studio,
    IStudioEvents events,
    ISettingsService settings,
    ISoundKeys keys,
    IOfflineRecording recording,
    IShellService shell,
    ISoundRecorder recorder,
    IMediaLibrary media,
    TimeProvider time,
    ILoggerFactory loggers)
    : ReconcilingWindowHost<GameSoundboardWindow, bool>(loggers.CreateLogger<WpfSoundboardWindowHost>(), "soundboard window"), ISoundboardWindowHost
{
    // Only touched on the UI thread.
    private SoundboardWindowModel? _model;

    protected override bool IsOpen(bool state) => state;

    protected override GameSoundboardWindow Create(bool state)
    {
        _model = new SoundboardWindowModel(studio, events, settings, keys, recording, time, loggers.CreateLogger<SoundboardWindowModel>(), recorder, media);
        return new GameSoundboardWindow(_model, settings, loggers.CreateLogger<GameSoundboardWindow>(), id =>
        {
            shell.ShowMainWindow();
            shell.NavigateTo("/soundboard?sound=" + Uri.EscapeDataString(id) + "&open=" + Guid.NewGuid().ToString("N"));
        });
    }

    protected override void Release()
    {
        _model?.Dispose();
        _model = null;
    }
}

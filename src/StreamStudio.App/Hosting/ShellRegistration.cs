using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StreamStudio.App.Components;
using StreamStudio.App.Recording;
using StreamStudio.App.Shell;
using StreamStudio.Core.Camera;
using StreamStudio.Core.Common;
using StreamStudio.Core.Engine;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Chat;
using StreamStudio.Core.Hotkeys;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Sounds;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.App.Hosting;

public static class ShellRegistration
{
    public static IServiceCollection AddStreamStudioShell(this IServiceCollection services)
    {
        services.AddScoped<IUiInterop, UiInterop>();
        services.AddSingleton<FileDropService>();
        services.AddSingletonAs<FileDropService, IFileDropService>();
        services.AddSingleton<IFilePickerService, WpfFilePickerService>();
        services.AddSingleton<IClipboardService, WpfClipboardService>();
        services.AddSingleton<ShellService>();
        services.AddSingletonAs<ShellService, IShellService, IShellNavigationRegistry>();
        services.AddSingleton<VelopackUpdateClient>();
        services.AddSingletonAs<VelopackUpdateClient, IAppUpdateClient>();
        services.AddSingleton<AppUpdateService>();
        services.AddSingletonAs<AppUpdateService, IAppUpdateService>();
        services.AddHostedService<AppUpdateWorker>();
        services.AddSingleton<WpfHotkeyService>();
        services.AddSingletonAs<WpfHotkeyService, IHotkeyService>();
        services.AddSingleton<WpfChatWindowHost>();
        services.AddSingletonAs<WpfChatWindowHost, IChatWindowHost>();
        services.AddSingleton<ChatWindowController>();
        services.AddSingletonAs<ChatWindowController, IChatWindow>();
        services.AddRestorableWindow<ChatWindowController>("chat window");
        services.AddSingleton<ChatWindowOnStream>();
        services.AddSingletonAs<ChatWindowOnStream, IChatWindowOnStream>();
        services.AddSingleton<SoundKeys>();
        services.AddSingletonAs<SoundKeys, ISoundKeys>();
        services.AddSingleton<WpfSoundboardWindowHost>();
        services.AddSingletonAs<WpfSoundboardWindowHost, ISoundboardWindowHost>();
        services.AddSingleton<SoundboardWindowController>();
        services.AddSingletonAs<SoundboardWindowController, ISoundboardWindow>();
        services.AddRestorableWindow<SoundboardWindowController>("soundboard window");
        services.AddSingleton<CameraWindowHost>();
        services.AddSingletonAs<CameraWindowHost, ICameraWindowHost>();
        services.AddSingleton<CameraWindowController>();
        services.AddSingletonAs<CameraWindowController, ICameraWindow>();
        services.AddRestorableWindow<CameraWindowController>("camera window");
        if (FakeAudioDevices.Enabled(Environment.GetEnvironmentVariable))
        {
            // Only for the checks that run the real app: pretend devices that play known tones, so nothing real is listened to.
            services.AddSingleton<FakeAudioDevices>();
            services.AddSingletonAs<FakeAudioDevices, IAudioDeviceCatalog, IAudioInputFactory>();
            // The same copy plays nothing when Play is pressed in My recordings.
            services.AddSingleton<IRecordingOutput, SilentRecordingOutput>();
        }
        else
        {
            services.AddSingleton<NAudioAudioDevices>();
            services.AddSingletonAs<NAudioAudioDevices, IAudioDeviceCatalog, IAudioInputFactory>();
            services.AddSingleton<IRecordingOutput, SoundPlayerOutput>();
        }

        services.AddSingleton<WpfRecorderWindowHost>();
        services.AddSingletonAs<WpfRecorderWindowHost, IRecorderWindowHost>();
        services.AddSingleton<SoundRecorder>();
        services.AddSingletonAs<SoundRecorder, ISoundRecorder>();
        services.AddSingleton<RecordingPlayer>();
        services.AddSingletonAs<RecordingPlayer, IRecordingPlayer>();
        services.AddSingleton<VoiceClips>();
        services.AddSingletonAs<VoiceClips, IVoiceClips>();
        services.AddHostedServiceAs<VoiceClips>();
        services.AddSingleton<IReelForgeEditor, ReelForgeEditor>();
        services.AddSingleton<IMagicMirrorWindow, MagicMirrorWindowHost>();
        services.AddSingleton<TrayIconService>();
        services.AddHostedServiceAs<TrayIconService>();
        services.AddSingleton(sp => new CloseQuestions(CloseMessageBox.Ask, sp.GetService<TimeProvider>(), sp.GetService<Microsoft.Extensions.Logging.ILogger<CloseQuestions>>()));
        services.AddHostedService<StartupRunKeyService>();
        services.AddHostedService<HotkeyCoordinator>();
        // Registered after AddStreamStudioObs, so this replaces Core's always-visible default.
        services.AddSingleton<WpfAppVisibility>();
        services.AddSingletonAs<WpfAppVisibility, IAppVisibility>();
        services.AddSingleton(sp => new MainWindow(
            sp,
            sp.GetRequiredService<AppPaths>(),
            sp.GetRequiredService<IStudioService>(),
            sp.GetRequiredService<ISettingsService>(),
            sp.GetRequiredService<IRelayEngine>(),
            sp.GetRequiredService<IStudioActivityGate>(),
            sp.GetRequiredService<IFileDropService>(),
            sp.GetRequiredService<CloseQuestions>(),
            sp.GetRequiredService<ILogger<MainWindow>>(),
            sp.GetService<IObsController>(),
            sp.GetService<WpfAppVisibility>(),
            sp.GetService<IOfflineRecording>(),
            sp.GetService<IEnginePreview>(),
            sp.GetService<TrayIconService>()));
        return services;
    }
}

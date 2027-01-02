using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StreamStudio.Core.Common;
using StreamStudio.Core.FaceLooks;
using StreamStudio.Core.Layouts;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Security;
using StreamStudio.Core.Shallot;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Sounds.Recorder;
using StreamStudio.Core.Studio;

using Microsoft.Extensions.Logging;
using StreamStudio.Core.History;

namespace StreamStudio.Core.Storage;

public static class StorageRegistration
{
    /// <summary>Registers settings, studio, saved layouts, saved looks, secret store, media library and "My recordings" services.</summary>
    public static IServiceCollection AddStreamStudioStorage(this IServiceCollection services) => services
        .AddSettings()
        .AddStudioAndLayouts()
        .AddSavedLooks()
        .AddSecrets()
        .AddMedia()
        .AddRecordings();

    private static IServiceCollection AddSettings(this IServiceCollection services)
    {
        services.AddSingleton(sp => new SettingsService(
            sp.GetRequiredService<AppPaths>(),
            sp.GetRequiredService<ILogger<SettingsService>>(),
            sp.GetService<IUndoHistory>(),
            () => sp.GetService<IStudioActivity>()?.Busy ?? StudioBusy.Nothing));
        services.AddSingleton<StudioActivity>();
        services.AddSingletonAs<StudioActivity, IStudioActivity, IStudioActivityGate>();
        services.AddSingletonAs<SettingsService, ISettingsService>();
        return services;
    }

    private static IServiceCollection AddStudioAndLayouts(this IServiceCollection services)
    {
        services.AddSingleton<StudioService>();
        services.AddSingletonAs<StudioService, IStudioService, IStudioStateProvider>();
        services.AddSingleton<IHostedService, StoreFlushService<StudioService>>();

        services.AddSingleton<ShallotService>();
        services.AddSingletonAs<ShallotService, IShallotService>();
        services.AddSingleton<IHostedService, StoreFlushService<ShallotService>>();

        services.AddSingleton<LayoutLibrary>();
        services.AddSingletonAs<LayoutLibrary, ILayoutLibrary>();
        return services;
    }

    private static IServiceCollection AddSavedLooks(this IServiceCollection services)
    {
        services.AddSingleton<FaceLookLibrary>();
        services.AddSingletonAs<FaceLookLibrary, IFaceLookLibrary>();
        return services;
    }

    private static IServiceCollection AddSecrets(this IServiceCollection services)
    {
        services.AddSingleton<SecretStore>();
        services.AddSingletonAs<SecretStore, ISecretStore>();
        return services;
    }

    private static IServiceCollection AddMedia(this IServiceCollection services)
    {
        services.AddSingleton<MediaLibrary>();
        services.AddSingletonAs<MediaLibrary, IMediaLibrary>();
        services.AddSingleton<IEmoteExporter>(sp => new EmoteExporter(
            sp.GetRequiredService<AppPaths>().EmotesDir,
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<EmoteExporter>>()));
        services.AddSingleton<IHostedService>(sp => new MediaCleanupHostedService(
            sp.GetRequiredService<AppPaths>(),
            sp.GetRequiredService<IStudioService>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<MediaCleanupHostedService>>()));
        return services;
    }

    private static IServiceCollection AddRecordings(this IServiceCollection services)
    {
        // One shared "My recordings" for the whole app: the recorder saves into it and every Record area reads from it.
        services.AddSingleton<RecordingLibrary>();
        services.AddSingletonAs<RecordingLibrary, IRecordingLibrary>();
        services.AddSingleton<SoundboardImporter>();
        services.AddSingletonAs<SoundboardImporter, ISoundboardImporter>();

        return services;
    }
}


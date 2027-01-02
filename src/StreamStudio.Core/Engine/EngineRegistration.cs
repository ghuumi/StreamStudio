using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using StreamStudio.Core.Chat;
using StreamStudio.Core.Common;
using StreamStudio.Core.Engine.Import;
using StreamStudio.Core.Engine.Import.Reimport;
using StreamStudio.Core.Engine.Import.Streamlabs;
using StreamStudio.Core.Layouts;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Processes;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tools;

namespace StreamStudio.Core.Engine;

public static class EngineRegistration
{
    /// <summary>Registers the built-in video engine's supervisor (it runs only while the built-in engine is chosen).</summary>
    public static IServiceCollection AddStreamStudioEngine(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new EngineSupervisorOptions());
        services.TryAddSingleton<HelperProcesses>();
        services.AddSingleton(sp =>
        {
            var supervisor = new EngineSupervisor(
                sp.GetRequiredService<ISettingsService>(),
                sp.GetRequiredService<IToolsManager>(),
                sp.GetRequiredService<IRelayEngine>(),
                sp.GetRequiredService<AppPaths>(),
                sp.GetRequiredService<ILogger<EngineSupervisor>>(),
                sp.GetRequiredService<EngineSupervisorOptions>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetService<HelperProcesses>(),
                activityGate: sp.GetService<IStudioActivityGate>());
            // The relay asks the engine for TikTok's own picture through this (it can't depend on the supervisor, which depends on it).
            sp.GetService<VerticalPictureLink>()?.Attach(new EngineVerticalPicture(supervisor, sp.GetRequiredService<ILogger<EngineVerticalPicture>>()));
            return supervisor;
        });
        services.AddSingletonAs<EngineSupervisor, IEngineSupervisor>();
        services.AddHostedServiceAs<EngineSupervisor>();
        services.AddSingleton<EnginePreviewService>();
        services.AddSingletonAs<EnginePreviewService, IEnginePreview>();
        services.AddSingleton<EngineFrameFeedService>();
        services.AddSingletonAs<EngineFrameFeedService, IEngineFrameFeed>();
        services.AddSingleton<TikTokLayoutService>();
        services.AddSingletonAs<TikTokLayoutService, ITikTokLayout>();
        services.AddSingleton<TikTokChatGuard>();
        services.AddSingletonAs<TikTokChatGuard, ITikTokChatGuard>();

        // Started with the app, so Twitch chat stays off TikTok's picture from the first moment, on every page.
        services.AddHostedServiceAs<TikTokChatGuard>();
        services.AddSingleton<IEngineHeadphones, EngineHeadphones>();
        services.TryAddSingleton(new ObsImportOptions());
        services.TryAddSingleton<IStreamlabsScenes, StreamlabsScenes>();
        services.AddSingleton<IObsImport>(sp => new ObsImportService(
            sp.GetRequiredService<ISettingsService>(),
            sp.GetRequiredService<IToolsManager>(),
            sp.GetRequiredService<IRelayEngine>(),
            sp.GetRequiredService<IEngineSupervisor>(),
            sp.GetRequiredService<IOverlayInfo>(),
            sp.GetService<IObsProcess>(),
            sp.GetRequiredService<AppPaths>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<ObsImportService>>(),
            sp.GetRequiredService<ObsImportOptions>()));
        services.AddSingleton<ISceneImportBringOver>(sp => new SceneImportBringOverService(
            sp.GetRequiredService<ISettingsService>(),
            sp.GetRequiredService<IToolsManager>(),
            sp.GetRequiredService<IRelayEngine>(),
            sp.GetRequiredService<IEngineSupervisor>(),
            sp.GetRequiredService<IOverlayInfo>(),
            sp.GetService<IObsProcess>(),
            sp.GetService<IStreamlabsScenes>(),
            sp.GetRequiredService<AppPaths>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<SceneImportBringOverService>>(),
            sp.GetRequiredService<ObsImportOptions>()));
        return services;
    }
}

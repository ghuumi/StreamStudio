using StreamStudio.Core.Common;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.Studio;

/// <summary>
/// Write side of the studio model (studio.json). <see cref="Update(string, Action{StudioState})"/> clones
/// <see cref="IStateSource{TState}.Current"/>, applies the change to the clone, saves it (debounced, atomic), publishes the
/// clone as the new snapshot and raises <see cref="Changed"/>. Thread-safe.
/// </summary>
public interface IStudioService : IStudioStateProvider, IStateStore<StudioState>
{
    /// <summary>Raised after the snapshot has been replaced, saying which area changed.</summary>
    new event EventHandler<StudioChangedEventArgs>? Changed;

    /// <param name="area">One of <see cref="StudioAreas"/>; tells listeners what changed.</param>
    StudioState Update(string area, Action<StudioState> mutate);

    /// <summary>
    /// Same, and records each property that changed in the undo history under <paramref name="description"/> (inside an
    /// action group it joins that action's entry). Live controls call the overload without a description, so they never enter the history.
    /// </summary>
    StudioState Update(string area, Action<StudioState> mutate, string? description, string? mergeKey = null) => Update(area, mutate);

    /// <summary>A change that doesn't say its area tells listeners anything may have changed (<see cref="StudioAreas.All"/>).</summary>
    StudioState IStateStore<StudioState>.Update(Action<StudioState> mutate) => Update(StudioAreas.All, mutate);

    /// <summary>Writes any debounced in-memory changes to studio.json immediately.</summary>
    Task FlushAsync() => Task.CompletedTask;

    /// <summary>Writes pending changes and reports whether the save succeeded.</summary>
    Task<bool> FlushAndConfirmAsync();
}

public static class StudioAreas
{
    public const string Soundboards = "soundboards";
    public const string Stickers = "stickers";
    public const string Goals = "goals";
    public const string Timers = "timers";
    public const string Texts = "texts";
    public const string Socials = "socials";
    public const string Screens = "screens";
    public const string Chat = "chat";
    public const string Alerts = "alerts";
    public const string All = "all";
}

/// <summary>
/// One-off overlay events that are not part of the saved state (sounds, celebrations, alerts).
/// Implemented by the overlay hub; used by the UI, global hotkeys and the tray menu.
/// </summary>
public interface IStudioEvents
{
    /// <summary>Plays a soundboard sound where <see cref="StudioState.SoundsOnStream"/> says: on stream (OBS overlay) or only in the app.</summary>
    void PlaySound(string soundId);

    /// <summary>Plays a sound only in the app (your headphones), whatever the on-stream setting is.</summary>
    void PreviewSound(string soundId);

    void StopAllSounds();

    /// <summary>Replays a goal's celebration (the automatic one fires once when the goal is reached).</summary>
    void Celebrate(string goalId);

    /// <summary>
    /// Shows an alert's popup on stream (when it has one), and plays its sound where <see cref="StudioState.SoundsOnStream"/>
    /// says, under the alert's id. The alert queue calls this one alert at a time.
    /// </summary>
    void ShowAlert(Alerts.AlertShow alert)
    {
    }

    /// <summary>
    /// Takes an alert's popup off. <paramref name="stopSound"/>: its sound stops too. The alert queue always asks for this,
    /// when the alert's time runs out and when she skips it, so a long sound can't play into the next alert.
    /// </summary>
    void EndAlert(string alertId, bool stopSound)
    {
    }

    /// <summary>Shows the stickers an event is set to show (see <see cref="StickerTrigger"/>). Null or empty does nothing.</summary>
    void TriggerStickers(StickerTrigger? trigger)
    {
    }
}

/// <summary>Plays one sound through an on-stream overlay and reports completion, not just delivery.</summary>
public interface IConfirmedSoundPlayback
{
    /// <param name="started">Called once the sound has really been sent to an overlay. It is not called when there is nowhere to play it.</param>
    Task<bool> PlayAsync(string id, string mediaId, double volume, CancellationToken cancellationToken, Action? started = null) =>
        PlayAsync(id, mediaId, volume, cancellationToken, started, null);

    Task<bool> PlayAsync(string id, string mediaId, double volume, CancellationToken cancellationToken, Action? started, SoundTrim? trim) =>
        PlayAsync(id, mediaId, volume, cancellationToken, started);
}

/// <summary>Facts about the local overlay server, e.g. for OBS setup and the Go Live pre-flight checklist.</summary>
public interface IOverlayInfo : INotifyChanged
{
    /// <summary>Full Browser Source URL for OBS, including the access token. Treat as a secret in logs.</summary>
    string OverlayUrl { get; }

    int Port { get; }

    /// <summary>True when the overlay could not use its saved port and moved (OBS must be set up again).</summary>
    bool PortChanged { get; }

    /// <summary>Overlay pages currently connected from inside OBS (window.obsstudio present).</summary>
    int ObsClientCount { get; }

    /// <summary>Overlay pages connected from normal browsers.</summary>
    int BrowserClientCount { get; }

    /// <summary>Generates a fresh overlay token and disconnects old overlay browsers.</summary>
    void ResetOverlayLink();
}

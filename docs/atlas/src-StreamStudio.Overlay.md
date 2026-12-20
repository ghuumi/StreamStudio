# src/StreamStudio.Overlay

[All projects](README.md) · [Reading guide](../repository-guide.md)

## src/StreamStudio.Overlay

| File | How to read it |
|---|---|
| [FeedSubscription.cs](../../src/StreamStudio.Overlay/FeedSubscription.cs) | One in-app listener on the overlay feed. It stays subscribed until a run of failures shows it is gone. Declares FeedSubscription. |
| [IOverlayFeed.cs](../../src/StreamStudio.Overlay/IOverlayFeed.cs) | In-process feed used by the app preview and preview-only audio player. Declares IOverlayFeed. |
| [OverlayEndpoints.cs](../../src/StreamStudio.Overlay/OverlayEndpoints.cs) | Declares OverlayEndpoints. Methods to explore: MapStreamStudioOverlay, IsAllowedHost, IsAllowedOrigin. |
| [OverlayHub.Broadcast.cs](../../src/StreamStudio.Overlay/OverlayHub.Broadcast.cs) | Studio, stream and chat events turned into messages for overlay pages, the in-app preview and client counts. Declares OverlayHub. |
| [OverlayHub.GoalsAndTimers.cs](../../src/StreamStudio.Overlay/OverlayHub.GoalsAndTimers.cs) | The work loop that checks goals, timers and auto-hide, and the timer maths it uses. Declares OverlayHub. |
| [OverlayHub.Shows.cs](../../src/StreamStudio.Overlay/OverlayHub.Shows.cs) | Alerts, celebrations and sticker triggers shown on the overlay. Declares OverlayHub. |
| [OverlayHub.Sounds.cs](../../src/StreamStudio.Overlay/OverlayHub.Sounds.cs) | Playing, previewing and stopping soundboard sounds, and waiting for overlays to confirm them. Declares OverlayHub. |
| [OverlayHub.cs](../../src/StreamStudio.Overlay/OverlayHub.cs) | Declares OverlayHub. Methods to explore: StartAsync, StopAsync, Dispose. |
| [OverlayRegistration.cs](../../src/StreamStudio.Overlay/OverlayRegistration.cs) | Declares OverlayRegistration. Methods to explore: AddStreamStudioOverlay, SelectPort, IsLoopbackPortFree. |
| [PreviewAudioPlayer.razor](../../src/StreamStudio.Overlay/PreviewAudioPlayer.razor) | Blazor component or shared Razor directives. Uses IJSRuntime, IOverlayFeed, ILogger&lt;PreviewAudioPlayer&gt;. |
| [PreviewAudioQueue.cs](../../src/StreamStudio.Overlay/PreviewAudioQueue.cs) | Holds the in-app player's messages until its script has loaded, then plays them in order. Used on the renderer's context only, so it takes no lock: between two awaits nothing else runs. Declares PreviewAudioQueue. |
| [SocketClient.cs](../../src/StreamStudio.Overlay/SocketClient.cs) | One connected overlay page: reads what it says and sends what it is given, in order. Declares SocketClient. |
| [StagePreview.razor](../../src/StreamStudio.Overlay/StagePreview.razor) | Blazor component or shared Razor directives. Uses IJSRuntime, IOverlayFeed. |
| [StreamStudio.Overlay.csproj](../../src/StreamStudio.Overlay/StreamStudio.Overlay.csproj) | Build definition for StreamStudio.Overlay. References: StreamStudio.Core.csproj. |
| [SubscriberSet.cs](../../src/StreamStudio.Overlay/SubscriberSet.cs) | One feed's in-app listeners. Adding, removing and copying them happen under the lock it's given (the hub's), so sending to the copy happens outside it. Declares SubscriberSet. |

## src/StreamStudio.Overlay/wwwroot

| File | How to read it |
|---|---|
| [overlay-boot.js](../../src/StreamStudio.Overlay/wwwroot/overlay-boot.js) | Starts the browser-source renderer and connects it to the overlay feed. |
| [overlay-errors.js](../../src/StreamStudio.Overlay/wwwroot/overlay-errors.js) | Tells Stream Studio about script problems in the overlay page, over the overlay's own connection, so they land in the log on this PC. Until that connection is up, up to five are kept and sent as soon as it is. |
| [overlay-interop.js](../../src/StreamStudio.Overlay/wwwroot/overlay-interop.js) | Start with: createPreview; handleMessage; setOptions. |
| [overlay-renderer.js](../../src/StreamStudio.Overlay/wwwroot/overlay-renderer.js) | Shared browser renderer for on-stream overlays and their in-app previews. |
| [overlay.css](../../src/StreamStudio.Overlay/wwwroot/overlay.css) | Styles the overlay in both the broadcast browser source and the app preview. |
| [platform-twitch.svg](../../src/StreamStudio.Overlay/wwwroot/platform-twitch.svg) | Twitch platform artwork for the overlay renderer. |
| [sound-playback.js](../../src/StreamStudio.Overlay/wwwroot/sound-playback.js) | See sound-playback.js in src/StreamStudio.Overlay/wwwroot. |

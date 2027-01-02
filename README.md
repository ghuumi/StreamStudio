# Stream Studio

Arrange a widescreen scene for Twitch and a vertical picture for TikTok from one Windows desktop app. Stream Studio integrates OBS Studio's video engine (libobs), so you can capture a game, position your camera, and send both pictures without running a separate copy of OBS Studio.

**Availability:** Build from source on 64-bit Windows 10 (version 2004 or later) or Windows 11. Start with the [build and run instructions](CONTRIBUTING.md#build-and-test); no public installer is required.

| I want to... | Start here |
|---|---|
| Understand the code | [Illustrated repository guide](docs/repository-guide.md): follow a live frame from the engine to the screen, then look up individual classes, files, and assets. |
| Use a shared storage account on Windows or Android | [StorageBuddy](docs/storage-buddy/README.md): connect directly to an Azure Blob container, then upload, download, create folders, rename, and delete. |
| Apply a BrandForge kit | [Brand kits](MANUAL.md#use-a-brandforge-kit): import its palette and typography, then use the same look in the app and on-stream graphics. |
| Set up a stream | [First run](MANUAL.md#first-run), [arrange the TikTok picture](MANUAL.md#arrange-tiktoks-picture), or [use an existing OBS setup](MANUAL.md#my-own-obs-advanced). |
| Install an approved release on a managed PC | [Managed deployment](MANUAL.md#managed-deployment): reuse the verified PowerShell process through endpoint management; a self-hosted runner requires an independently restricted runner group or isolated repository. |
| Explore the product | [Full manual](MANUAL.md): scenes, sources, chat, alerts, soundboards, recordings, troubleshooting, and version history. |
| Make a change | [Contributor guide](CONTRIBUTING.md): tools, tests, project conventions, and pull requests. |

The desktop shell uses WPF and Blazor. A separate process hosts libobs; it exchanges commands with the app over a named pipe and sends preview pixels through shared memory. MediaMTX and FFmpeg relay the stream to the selected destinations. StorageBuddy is a separate .NET MAUI Blazor Hybrid app in the same solution: it shares no runtime, sign-in, or data with Stream Studio and ReelForge. See the [architecture and asset maps](docs/repository-guide.md) for what lives on each side of those boundaries.

[Privacy](PRIVACY.md) · [Report a security issue](SECURITY.md) · [GPL-3.0-or-later](LICENSE) · [Third-party software](THIRD-PARTY-NOTICES.md)

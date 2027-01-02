using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Tests.Storage;
using StreamStudio.Core.Tools;

namespace StreamStudio.Core.Tests.Relay;

public sealed class RelayEngineTests
{
    [Fact]
    public async Task StartWithToolsNotReady_IsStoppedWithToolsProblem_AndStartsWhenToolsChange()
    {
        var fx = RelayTestFixture.Create(toolsReady: false);
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);
        Assert.Equal(RelayPhase.Stopped, fx.Engine.Status.Phase);
        Assert.Contains("tools", fx.Engine.Status.Problem!, StringComparison.OrdinalIgnoreCase);

        fx.Tools.SetReady();
        await fx.WaitForPhaseAsync(RelayPhase.WaitingForObs);

        Assert.Single(fx.Launcher.MediaMtxProcesses);
    }

    [Fact]
    public async Task Start_GoesStartingThenWaitingForObs_ThenLiveWhenPathAppears_ThenBackToWaitingWhenItDisappears()
    {
        var fx = RelayTestFixture.Create();
        var phases = fx.CapturePhases();
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);

        Assert.Contains(RelayPhase.Starting, phases);
        Assert.Equal(RelayPhase.WaitingForObs, fx.Engine.Status.Phase);

        fx.Api.Live = RelayTestFixture.Live();
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForPhaseAsync(RelayPhase.Live);

        fx.Api.Live = null;
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForPhaseAsync(RelayPhase.WaitingForObs);
    }

    [Fact]
    public async Task Start_PortBusy_IsErrorWithPortMessage()
    {
        var port = RelayTestFixture.FreePort();
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, port);
        listener.Start();
        var fx = RelayTestFixture.Create(settings: RelayTestFixture.DefaultSettings(s => s.Relay.IngestPort = port));

        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(RelayPhase.Error, fx.Engine.Status.Phase);
        Assert.Contains("Port", fx.Engine.Status.Problem);
    }

    [Fact]
    public async Task Start_MediaMtxWin32Exception_IsErrorWithAntivirusMessage_AndDoesNotThrow()
    {
        var fx = RelayTestFixture.Create();
        fx.Launcher.ThrowForMediaMtx = new Win32Exception("blocked");

        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(RelayPhase.Error, fx.Engine.Status.Phase);
        Assert.Contains("antivirus", fx.Engine.Status.Problem!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HostedStartAsync_ReturnsImmediately()
    {
        var fx = RelayTestFixture.Create();
        fx.Api.Throw = true;
        var sw = Stopwatch.StartNew();

        await ((Microsoft.Extensions.Hosting.IHostedService)fx.Engine).StartAsync(TestContext.Current.CancellationToken);

        Assert.True(sw.Elapsed < TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public async Task ConcurrentStartStopAndToolsChanged_StartOnlyOneMediaMtx()
    {
        var fx = RelayTestFixture.Create();
        var start1 = fx.Engine.StartAsync(TestContext.Current.CancellationToken);
        var start2 = fx.Engine.StartAsync(TestContext.Current.CancellationToken);
        var stop = fx.Engine.StopAsync(TestContext.Current.CancellationToken);
        fx.Tools.RaiseChanged();
        await Task.WhenAll(start1, start2, stop);
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);

        Assert.Single(fx.Launcher.MediaMtxProcesses, p => !p.Killed);
    }

    [Fact]
    public async Task StartWhileRunning_RestartsCleanly()
    {
        var fx = RelayTestFixture.Create();
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);
        var old = Assert.Single(fx.Launcher.MediaMtxProcesses);

        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);

        Assert.True(old.QuitRequested || old.Killed || old.HasExited);
        Assert.Equal(2, fx.Launcher.MediaMtxProcesses.Count);
        Assert.Single(fx.Launcher.MediaMtxProcesses, p => !p.Killed && !p.HasExited);
    }

    [Fact]
    public async Task MediaMtxExit_StopsDestinations_AndRestartsWithBackoff_1_2_5_10_30()
    {
        var fx = RelayTestFixture.Create(settings: RelayTestFixture.OneDestination(DestinationMode.Copy));
        fx.Secrets.Set(SecretNames.DestinationKey("tiktok"), "stream-secret");
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);
        fx.Api.Live = RelayTestFixture.Live();
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForPhaseAsync(RelayPhase.Live);
        await fx.WaitForConnectingProcessAsync("tiktok");
        var ffmpeg = Assert.Single(fx.Launcher.DestinationProcesses);

        fx.Launcher.MediaMtxProcesses.Last().TriggerExit();
        fx.Time.Advance(TimeSpan.FromSeconds(2));
        await fx.WaitForMediaMtxCountAsync(2);

        Assert.True(ffmpeg.QuitRequested || ffmpeg.Killed || ffmpeg.HasExited);
        Assert.Contains(fx.StatusProblems, p => p.Contains("1 seconds", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ThreeFailedRestartsInARow_IsErrorWithRelayKeepsStoppingProblem_WithMaskedLastLine()
    {
        var fx = RelayTestFixture.Create();
        fx.Masker.Register("topsecret");
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);
        for (var i = 0; i < 4; i++)
        {
            fx.Launcher.MediaMtxProcesses.Last().PushStdErr("last line topsecret");
            fx.Launcher.MediaMtxProcesses.Last().TriggerExit();
            fx.Time.Advance(TimeSpan.FromSeconds(3 + i * 3));
            await fx.WaitForAsync(() => fx.Engine.Status.Phase == RelayPhase.Error || fx.Launcher.MediaMtxProcesses.Count > i + 1);
            if (fx.Engine.Status.Phase == RelayPhase.Error) break;
        }

        Assert.Equal(RelayPhase.Error, fx.Engine.Status.Phase);
        Assert.Contains("keeps stopping", fx.Engine.Status.Problem!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("topsecret", fx.Engine.Status.Problem);
    }

    [Fact]
    public async Task ApiFailures_LogOncePerStateChange()
    {
        var fx = RelayTestFixture.Create();
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);
        fx.Api.Throw = true;

        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForAsync(() => fx.Logger.Events.Any(e => e.Contains("relay status", StringComparison.OrdinalIgnoreCase)));
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForAsync(() => fx.Engine.Status.Phase is RelayPhase.Starting or RelayPhase.Error);

        Assert.Equal(1, fx.Logger.Events.Count(e => e.Contains("relay status", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task OnlyEnabledDestinationsWithServerAndKey_GetSupervisors()
    {
        var fx = RelayTestFixture.Create(settings: RelayTestFixture.DefaultSettings(s =>
        {
            s.Relay.Encoder = EncoderPreference.X264;
            s.Destinations =
            [
                new() { Id = "twitch", Kind = DestinationKind.Twitch, DisplayName = "Twitch", Enabled = true, ServerUrl = DestinationSettings.TwitchDefaultServer, Mode = DestinationMode.Copy },
                new() { Id = "tiktok", Kind = DestinationKind.TikTok, DisplayName = "TikTok", Enabled = true, ServerUrl = "rtmp://example/live", Mode = DestinationMode.Vertical },
                new() { Id = "youtube", Kind = DestinationKind.YouTube, DisplayName = "YouTube", Enabled = false, ServerUrl = DestinationSettings.YouTubeDefaultServer, Mode = DestinationMode.Copy },
            ];
        }));
        fx.Secrets.Set(SecretNames.DestinationKey("twitch"), "tw");
        fx.Secrets.Set(SecretNames.DestinationKey("tiktok"), "tt");

        await fx.StartLiveAsync();
        await fx.WaitForAsync(() => fx.Launcher.DestinationProcesses.Count == 2);

        Assert.Equal(2, fx.Launcher.DestinationProcesses.Count);
        Assert.Contains(fx.Launcher.DestinationProcesses, p => p.Arguments.Contains("rtmp://example/live/tt"));
        Assert.DoesNotContain(fx.Launcher.DestinationProcesses, p => p.Arguments.Any(a => a.Contains("youtube", StringComparison.OrdinalIgnoreCase)));
    }

    [Theory]
    [InlineData("tiktok", DestinationKind.TikTok, "TikTok")]
    [InlineData("twitch", DestinationKind.Twitch, "Twitch")]
    public async Task Disabled_IsOff_MissingKey_ShowsAddYourKeyMessage(string id, DestinationKind kind, string displayName)
    {
        var fx = RelayTestFixture.Create(settings: RelayTestFixture.DefaultSettings(s =>
        {
            s.Destinations =
            [
                new() { Id = id, Kind = kind, DisplayName = displayName, Enabled = false, ServerUrl = "rtmp://example/live", Mode = DestinationMode.Copy },
                new() { Id = "missing", Kind = kind, DisplayName = displayName, Enabled = true, ServerUrl = "rtmp://example/live", Mode = DestinationMode.Copy },
            ];
        }));

        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(DestinationPhase.Off, fx.Engine.Status.Destinations.Single(d => d.Id == id).Phase);
        Assert.Contains($"Add your {displayName} stream key", fx.Engine.Status.Destinations.Single(d => d.Id == "missing").LastError);
    }

    [Fact]
    public async Task InvalidServer_ShowsStoppedWithUrlError_MissingFfmpeg_ShowsStoppedWithToolsError()
    {
        var fx = RelayTestFixture.Create(settings: RelayTestFixture.DefaultSettings(s =>
        {
            s.Destinations =
            [
                new() { Id = "bad", Kind = DestinationKind.Custom, DisplayName = "Bad", Enabled = true, ServerUrl = "http://example/live", Mode = DestinationMode.Copy },
                new() { Id = "missingffmpeg", Kind = DestinationKind.Custom, DisplayName = "Missing", Enabled = true, ServerUrl = "rtmp://example/live", Mode = DestinationMode.Copy },
            ];
        }));
        fx.Secrets.Set(SecretNames.DestinationKey("bad"), "key");
        fx.Secrets.Set(SecretNames.DestinationKey("missingffmpeg"), "key");
        fx.Tools.ForceMissingFfmpeg = true;

        await fx.StartLiveAsync();
        // Destinations are evaluated just after the ingest goes live, so wait for their result.
        await fx.WaitForAsync(() => fx.Engine.Status.Destinations.Single(d => d.Id == "missingffmpeg") is { Phase: DestinationPhase.Stopped, LastError: not null });

        var missing = fx.Engine.Status.Destinations.Single(d => d.Id == "missingffmpeg");
        Assert.Equal(DestinationPhase.Stopped, missing.Phase);
        Assert.Contains("FFmpeg", missing.LastError);

        var fxInvalid = RelayTestFixture.Create(settings: RelayTestFixture.DefaultSettings(s =>
        {
            s.Destinations =
            [
                new() { Id = "bad", Kind = DestinationKind.Custom, DisplayName = "Bad", Enabled = true, ServerUrl = "http://example/live", Mode = DestinationMode.Copy },
            ];
        }));
        fxInvalid.Secrets.Set(SecretNames.DestinationKey("bad"), "key");
        await fxInvalid.StartLiveAsync();
        await fxInvalid.WaitForAsync(() => fxInvalid.Engine.Status.Destinations.Single(d => d.Id == "bad") is { Phase: DestinationPhase.Stopped, LastError: not null });
        var bad = fxInvalid.Engine.Status.Destinations.Single(d => d.Id == "bad");
        Assert.Equal(DestinationPhase.Stopped, bad.Phase);
        Assert.Contains("RTMP", bad.LastError!, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(nameof(DestinationSettings.ServerUrl))]
    [InlineData(nameof(DestinationSettings.Mode))]
    [InlineData(nameof(DestinationSettings.Enabled))]
    [InlineData("key")]
    public async Task ChangeKeyModeServerOrEnabledWhileLive_SetsPendingChanges(string changed)
    {
        var fx = RelayTestFixture.Create(settings: RelayTestFixture.OneDestination(DestinationMode.Copy));
        fx.Secrets.Set(SecretNames.DestinationKey("tiktok"), "old");
        await fx.StartLiveAsync();
        await fx.WaitForConnectingProcessAsync("tiktok");

        if (changed == "key")
        {
            fx.Secrets.Set(SecretNames.DestinationKey("tiktok"), "new");
        }
        else
        {
            fx.Settings.Update(s =>
            {
                var d = s.Destinations.Single(d => d.Id == "tiktok");
                if (changed == nameof(DestinationSettings.ServerUrl)) d.ServerUrl = "rtmp://new/live";
                if (changed == nameof(DestinationSettings.Mode)) d.Mode = DestinationMode.Vertical;
                if (changed == nameof(DestinationSettings.Enabled)) d.Enabled = false;
            });
        }

        Assert.True(fx.Engine.Status.Destinations.Single(d => d.Id == "tiktok").PendingChanges);
    }

    [Fact]
    public async Task ApplyNow_RestartsOnlyThatDestination()
    {
        var fx = RelayTestFixture.Create(settings: RelayTestFixture.DefaultSettings(s =>
        {
            s.Destinations =
            [
                new() { Id = "tiktok", Kind = DestinationKind.TikTok, DisplayName = "TikTok", Enabled = true, ServerUrl = "rtmp://one/live", Mode = DestinationMode.Copy },
                new() { Id = "twitch", Kind = DestinationKind.Twitch, DisplayName = "Twitch", Enabled = true, ServerUrl = DestinationSettings.TwitchDefaultServer, Mode = DestinationMode.Copy },
            ];
        }));
        fx.Secrets.Set(SecretNames.DestinationKey("tiktok"), "old");
        fx.Secrets.Set(SecretNames.DestinationKey("twitch"), "tw");
        await fx.StartLiveAsync();
        await fx.WaitForAsync(() => fx.Launcher.DestinationProcesses.Count == 2);
        var twitch = fx.Launcher.DestinationProcesses.Single(p => p.SendsToKey("tw"));
        var oldTikTok = fx.Launcher.DestinationProcesses.Single(p => p.SendsToKey("old"));
        fx.Secrets.Set(SecretNames.DestinationKey("tiktok"), "new");

        await fx.Engine.ApplyNowAsync("tiktok", TestContext.Current.CancellationToken);
        await fx.WaitForAsync(() => fx.Launcher.DestinationProcesses.Count >= 3);

        Assert.True(oldTikTok.QuitRequested || oldTikTok.Killed || oldTikTok.HasExited);
        Assert.False(twitch.QuitRequested || twitch.Killed || twitch.HasExited);
        Assert.Contains(fx.Launcher.DestinationProcesses, p => p.SendsToKey("new"));
    }

    [Fact]
    public async Task DisableThenApplyNow_Stops_EnableThenApplyNow_Starts()
    {
        var fx = RelayTestFixture.Create(settings: RelayTestFixture.OneDestination(DestinationMode.Copy));
        fx.Secrets.Set(SecretNames.DestinationKey("tiktok"), "key");
        await fx.StartLiveAsync();
        await fx.WaitForConnectingProcessAsync("tiktok");
        var first = Assert.Single(fx.Launcher.DestinationProcesses);

        fx.Settings.Update(s => s.Destinations.Single().Enabled = false);
        await fx.Engine.ApplyNowAsync("tiktok", TestContext.Current.CancellationToken);
        Assert.True(first.QuitRequested || first.Killed || first.HasExited);

        fx.Settings.Update(s => s.Destinations.Single().Enabled = true);
        await fx.Engine.ApplyNowAsync("tiktok", TestContext.Current.CancellationToken);
        await fx.WaitForAsync(() => fx.Launcher.DestinationProcesses.Count >= 2);
    }

    [Fact]
    public async Task NewKey_AppliesOnNextGoLive_WithoutApplyNow()
    {
        var fx = RelayTestFixture.Create(settings: RelayTestFixture.OneDestination(DestinationMode.Copy));
        fx.Secrets.Set(SecretNames.DestinationKey("tiktok"), "old");
        await fx.StartLiveAsync();
        await fx.WaitForAsync(() => fx.Launcher.DestinationProcesses.Any(p => p.SendsToKey("old")));

        fx.Api.Live = null;
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForPhaseAsync(RelayPhase.WaitingForObs);
        fx.Secrets.Set(SecretNames.DestinationKey("tiktok"), "new");
        fx.Api.Live = RelayTestFixture.Live();
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForAsync(() => fx.Launcher.DestinationProcesses.Any(p => p.SendsToKey("new")));

        Assert.DoesNotContain(fx.Launcher.DestinationProcesses.Skip(1), p => p.SendsToKey("old"));
    }

    [Fact]
    public async Task StatusChanged_TrailingUpdateIsDeliveredWithin250ms()
    {
        var fx = RelayTestFixture.Create();
        var seen = new List<RelayPhase>();
        fx.Engine.StatusChanged += (_, _) => seen.Add(fx.Engine.Status.Phase);
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);

        fx.Api.Live = RelayTestFixture.Live();
        fx.Time.Advance(TimeSpan.FromMilliseconds(50));
        fx.Api.Live = null;
        fx.Time.Advance(TimeSpan.FromMilliseconds(50));
        fx.Api.Live = RelayTestFixture.Live(video: "AV1");
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForPhaseAsync(RelayPhase.Live);
        fx.Time.Advance(TimeSpan.FromMilliseconds(250));
        await fx.WaitForAsync(() => seen.LastOrDefault() == RelayPhase.Live);

        Assert.Equal(RelayPhase.Live, seen.Last());
    }

    [Fact]
    public async Task RegenerateWhileLive_Throws_AndWhileStopped_ChangesKey()
    {
        var fx = RelayTestFixture.Create();
        var before = fx.Engine.ObsStreamKey;
        await fx.StartLiveAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => fx.Engine.RegeneratePublishKeyAsync(TestContext.Current.CancellationToken));
        await fx.Engine.StopAsync(TestContext.Current.CancellationToken);
        await fx.Engine.RegeneratePublishKeyAsync(TestContext.Current.CancellationToken);

        Assert.NotEqual(before, fx.Engine.ObsStreamKey);
    }

    [Fact]
    public void ObsStreamKey_NeverEmpty_BeforeToolsReady_AndStableAcrossCalls()
    {
        var fx = RelayTestFixture.Create(toolsReady: false);

        var first = fx.Engine.ObsStreamKey;
        var second = fx.Engine.ObsStreamKey;

        Assert.False(first.EndsWith("pass=", StringComparison.Ordinal));
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task EncoderDetection_WarmsInBackground_AndCacheInvalidatesOnEncoderSettingChange()
    {
        var fx = RelayTestFixture.Create();
        fx.Launcher.EncoderProbeExitCodes["h264_nvenc"] = 0;
        fx.Tools.RaiseChanged();
        await fx.WaitForAsync(() => fx.Launcher.ProbeProcesses.Any());

        var warmedCount = fx.Launcher.ProbeProcesses.Count;
        fx.Settings.Update(s => s.Relay.Encoder = EncoderPreference.Qsv);
        await fx.WaitForAsync(() => fx.Launcher.ProbeProcesses.Count > warmedCount);

        Assert.Contains(fx.Launcher.ProbeProcesses, p => p.Arguments.Contains("h264_qsv"));
    }

    [Fact]
    public async Task EncoderDetection_StartedBeforeAChange_DoesNotLeaveItsAnswerBehind()
    {
        var fx = RelayTestFixture.Create(RelayTestFixture.DefaultSettings(s => s.Relay.Encoder = EncoderPreference.Auto));
        fx.Launcher.EncoderProbeExitCodes["h264_nvenc"] = 0;
        fx.Launcher.HoldProbes = true;
        var stale = fx.Engine.DetectVerticalEncoderAsync(TestContext.Current.CancellationToken);
        await fx.WaitForAsync(() => fx.Launcher.ProbeProcesses.Any());
        var held = fx.Launcher.ProbeProcesses[0];

        fx.Launcher.HoldProbes = false;
        fx.Settings.Update(s => s.Relay.Encoder = EncoderPreference.Qsv);
        await fx.WaitForAsync(() => fx.Launcher.ProbeProcesses.Any(p => p.Arguments.Contains("h264_qsv")));
        held.TriggerExit(0);
        Assert.Equal("h264_nvenc", (await stale).Encoder);

        var now = await fx.Engine.DetectVerticalEncoderAsync(TestContext.Current.CancellationToken);

        Assert.Equal("libx264", now.Encoder);
    }

    [Fact]
    public async Task EncoderDetection_ProbesWithAFrameGraphicsCardsAccept_AndPicksNvencFirst()
    {
        var fx = RelayTestFixture.Create(RelayTestFixture.DefaultSettings(s => s.Relay.Encoder = EncoderPreference.Auto));
        fx.Launcher.EncoderProbeExitCodes["h264_nvenc"] = 0;

        var info = await fx.Engine.DetectVerticalEncoderAsync(TestContext.Current.CancellationToken);

        Assert.Equal("h264_nvenc", info.Encoder);
        var probe = fx.Launcher.ProbeProcesses.First(p => p.Arguments.Contains("h264_nvenc"));
        var source = probe.Arguments.Single(a => a.StartsWith("testsrc2=", StringComparison.Ordinal));
        var size = System.Text.RegularExpressions.Regex.Match(source, @"size=(\d+)x(\d+)");
        Assert.True(size.Success, source);
        // NVENC refuses frames under about 145x49; 128x128 failed on an NVIDIA RTX card.
        Assert.True(int.Parse(size.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) >= 256, source);
        Assert.True(int.Parse(size.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) >= 256, source);
    }

    [Fact]
    public async Task AV1AndHevcIngest_ProduceWarnings_Av1IsClassifiedAsVideo()
    {
        using var json = System.Text.Json.JsonDocument.Parse("""{"available":true,"tracks2":[{"codec":"AV1","codecProps":{"width":1920,"height":1080}},{"codec":"MPEG-4 Audio"}],"inboundBytes":5}""");
        var ingest = MediaMtxApi.ParseLive(json.RootElement);
        var fx = RelayTestFixture.Create();

        Assert.Equal("AV1", ingest!.VideoCodec);
        fx.Api.Live = ingest;
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForPhaseAsync(RelayPhase.Live);
        Assert.Contains(fx.Engine.Status.Warnings, w => w.Contains("AV1"));

        fx.Api.Live = RelayTestFixture.Live(video: "HEVC");
        fx.Time.Advance(TimeSpan.FromSeconds(1));
        await fx.WaitForAsync(() => fx.Engine.Status.Warnings.Any(w => w.Contains("HEVC")));
    }

    [Fact]
    public async Task IncomingStream_WhileItsRecordingStarts_IsAPendingStart_UntilLiveIsShown()
    {
        var (fx, title) = await IngestWithRecordingTitlePendingAsync();
        var activity = fx.Activity!;

        // Nothing shows as busy yet, so only the pending start keeps an update from closing the app on this stream.
        Assert.Equal(StudioBusy.Nothing, activity.Busy);
        Assert.Equal(StudioBusy.Streaming, PendingStarts(activity));
        Assert.Equal(1L, activity.StartVersion);

        title.Answer("Raid night");
        await fx.WaitForPhaseAsync(RelayPhase.Live);
        await fx.WaitForAsync(() => PendingStarts(activity) == StudioBusy.Nothing);

        Assert.Equal(StudioBusy.Streaming, activity.Busy);
        var polls = fx.Api.Calls;
        await fx.WaitForAsync(() => fx.Api.Calls >= polls + 2);
        Assert.Equal(1L, activity.StartVersion);
    }

    [Fact]
    public async Task IncomingStream_WhoseRecordingCannotStart_ReleasesItsPendingStart()
    {
        var (fx, title) = await IngestWithRecordingTitlePendingAsync();
        var activity = fx.Activity!;
        Assert.Equal(StudioBusy.Streaming, PendingStarts(activity));

        title.Fail(new HttpRequestException("Twitch didn't answer."));
        await fx.WaitForAsync(() => PendingStarts(activity) == StudioBusy.Nothing);

        Assert.NotEqual(RelayPhase.Live, fx.Engine.Status.Phase);
        Assert.Equal(StudioBusy.Nothing, activity.Busy);
    }

    [Fact]
    public async Task IncomingStream_WhenTheRelayStopsBeforeLive_ReleasesItsPendingStart()
    {
        var (fx, _) = await IngestWithRecordingTitlePendingAsync();
        var activity = fx.Activity!;
        Assert.Equal(StudioBusy.Streaming, PendingStarts(activity));

        await fx.Engine.StopAsync(TestContext.Current.CancellationToken);

        Assert.Equal(StudioBusy.Nothing, PendingStarts(activity));
        Assert.Equal(StudioBusy.Nothing, activity.Busy);
    }

    [Fact]
    public async Task IncomingStream_AfterAnUpdateHasCommitted_StillGoesLive()
    {
        var title = new HeldTitle();
        title.Answer(null);
        var fx = RelayTestFixture.Create(recordingTitle: title, withActivity: true);
        var activity = fx.Activity!;
        activity.BlockNewStarts().Commit();
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);

        fx.Api.Live = RelayTestFixture.Live();
        await fx.WaitForPhaseAsync(RelayPhase.Live);

        Assert.Equal(0L, activity.StartVersion);
        Assert.Equal(StudioBusy.Streaming, activity.Busy);
    }

    // A stream has arrived but its recording is still waiting for the stream's title, so the relay doesn't show Live yet.
    private static async Task<(RelayTestFixture Fx, HeldTitle Title)> IngestWithRecordingTitlePendingAsync()
    {
        var title = new HeldTitle();
        var fx = RelayTestFixture.Create(recordingTitle: title, withActivity: true);
        await fx.Engine.StartAsync(TestContext.Current.CancellationToken);
        fx.Api.Live = RelayTestFixture.Live();
        await fx.WaitForAsync(() => title.Asked.IsCompleted);
        return (fx, title);
    }

    // What an update checks for pending starts before it closes the app.
    private static StudioBusy PendingStarts(StudioActivity activity)
    {
        using var block = activity.BlockNewStarts();
        return block.PendingStarts;
    }
}

internal sealed class RelayTestFixture
{
    private RelayTestFixture(AppSettings settings, bool toolsReady, bool attachPicture, ISecureConnectionCheck? secureCheck, ITrustedRootsFile? trustedRoots, FakeLan? lan, string? root, IStreamRecordingTitle? recordingTitle, bool withActivity)
    {
        Time = new FakeTimeProvider(DateTimeOffset.Parse("2026-01-01T00:00:00Z"));
        Settings = new InMemorySettings(settings);
        Secrets = new FakeSecrets();
        Tools = new FakeTools(toolsReady);
        Masker = new SecretMasker();
        Launcher = new ScriptedProcessLauncher();
        Api = new FakeMediaMtxApi();
        Logger = new ListLogger<RelayEngine>();
        Picture = new FakeVerticalPictureEngine(Api, Launcher);
        var link = new VerticalPictureLink();
        if (attachPicture) link.Attach(Picture);
        Paths = AppPaths.ForRoot(root ?? NewRoot());
        Lan = lan;
        if (recordingTitle is not null)
            Recording = new StreamRecording(Settings, Tools, Paths, Masker, NullLogger<StreamRecording>.Instance, launcher: Launcher, title: recordingTitle, time: Time);
        if (withActivity)
        {
            // The real gate looks the relay and its recording up only when asked, so the engine can be given the gate first.
            var services = new ServiceCollection().AddSingleton<IRelayEngine>(_ => Engine!);
            if (Recording is not null) services.AddSingleton<IStreamRecording>(Recording);
            Activity = new StudioActivity(services.BuildServiceProvider());
        }

        // The home-network seams are only replaced when a test asks for them, so other tests keep the real port check.
        Engine = lan is null
            ? new RelayEngine(Settings, Secrets, Tools, Masker, Masker, Paths, Time, Logger, Launcher, Api, verticalLink: link, secureCheck: secureCheck, trustedRoots: trustedRoots, recording: Recording, activityGate: Activity)
            : new RelayEngine(Settings, Secrets, Tools, Masker, Masker, Paths, Time, Logger, Launcher, Api, verticalLink: link, secureCheck: secureCheck, trustedRoots: trustedRoots, recording: Recording, activityGate: Activity)
            {
                ResolveName = lan.ResolveAsync,
                LocalAddressToward = lan.LocalAddressToward,
                CanListen = lan.CanListen,
            };
        Engine.StatusChanged += (_, _) =>
        {
            if (Engine.Status.Problem is not null) StatusProblems.Add(Engine.Status.Problem);
        };
    }

    public RelayEngine Engine { get; }
    public AppPaths Paths { get; }

    /// <summary>The fake home network, when the test passed one.</summary>
    public FakeLan? Lan { get; }

    /// <summary>The stream's real recording (its title comes from the test), when the test asked for one.</summary>
    public StreamRecording? Recording { get; }

    /// <summary>The real record of what is running and starting, when the test asked for it; the relay takes its starts through it.</summary>
    public StudioActivity? Activity { get; }
    public FakeTimeProvider Time { get; }
    public InMemorySettings Settings { get; }
    public FakeSecrets Secrets { get; }
    public FakeTools Tools { get; }
    public SecretMasker Masker { get; }
    public ScriptedProcessLauncher Launcher { get; }
    public FakeMediaMtxApi Api { get; }

    /// <summary>The built-in engine's TikTok picture (used only when the settings choose the built-in engine).</summary>
    public FakeVerticalPictureEngine Picture { get; }
    public ListLogger<RelayEngine> Logger { get; }
    public List<string> StatusProblems { get; } = [];

    /// <summary>
    /// The list of trusted certificate authorities the relay's FFmpeg is given when the test doesn't pass one: without
    /// a list, the relay never starts FFmpeg for a secure (rtmps://) address.
    /// </summary>
    public const string DefaultTrustedRoots = @"C:\fake\roots.pem";

    public static RelayTestFixture Create(AppSettings? settings = null, bool toolsReady = true, bool attachPicture = true, ISecureConnectionCheck? secureCheck = null, ITrustedRootsFile? trustedRoots = null, FakeLan? lan = null, string? root = null, IStreamRecordingTitle? recordingTitle = null, bool withActivity = false) =>
        new(settings ?? DefaultSettings(), toolsReady, attachPicture, secureCheck, trustedRoots ?? new FakeTrustedRoots(DefaultTrustedRoots), lan, root, recordingTitle, withActivity);

    /// <summary>A new folder for the app's files (the relay's runtime folder is in it), named <paramref name="prefix"/> and a unique part.</summary>
    public static string NewRoot(string prefix = "ss-relay-engine-") => Path.Combine(AppContext.BaseDirectory, "test-runs", prefix + Guid.NewGuid().ToString("N"));

    public static AppSettings DefaultSettings(Action<AppSettings>? mutate = null)
    {
        var settings = new AppSettings();
        settings.Relay.IngestPort = FreePort();
        settings.Relay.Encoder = EncoderPreference.X264;
        settings.Destinations = [];
        mutate?.Invoke(settings);
        return settings;
    }

    public static AppSettings OneDestination(DestinationMode mode) => DefaultSettings(s =>
    {
        s.Destinations =
        [
            new() { Id = "tiktok", Kind = DestinationKind.TikTok, DisplayName = "TikTok", Enabled = true, ServerUrl = "rtmp://example/live", Mode = mode },
        ];
    });

    public static IngestInfo Live(string video = "H264", int width = 1920, int height = 1080) => new(video, width, height, "MPEG-4 Audio", 1024);

    public static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public List<RelayPhase> CapturePhases()
    {
        var phases = new List<RelayPhase>();
        Engine.StatusChanged += (_, _) => phases.Add(Engine.Status.Phase);
        return phases;
    }

    public async Task StartLiveAsync()
    {
        await Engine.StartAsync(TestContext.Current.CancellationToken);
        Api.Live = Live();
        Time.Advance(TimeSpan.FromSeconds(1));
        await WaitForPhaseAsync(RelayPhase.Live);
    }

    public async Task WaitForPhaseAsync(RelayPhase phase) => await WaitForAsync(() => Engine.Status.Phase == phase);

    public async Task WaitForDestinationAsync(string id, DestinationPhase phase) =>
        await WaitForAsync(() => DestinationIsIn(id, phase));

    // For a test that then reads how long is left until a retry: the clock stays still while waiting, so the seconds left
    // can't drift. Only the clock would correct a status that two threads published out of order, so each check asks for
    // it to be published again.
    public async Task WaitForRetryAsync(string id) =>
        await WaitForAsync(() =>
        {
            Settings.Update(_ => { });
            return DestinationIsIn(id, DestinationPhase.Retrying);
        }, TimeSpan.Zero);

    private bool DestinationIsIn(string id, DestinationPhase phase) => Engine.Status.Destinations.FirstOrDefault(d => d.Id == id)?.Phase == phase;

    // The engine reports Connecting just before it launches FFmpeg, so tests that use the process wait for both.
    public async Task WaitForConnectingProcessAsync(string id, int processCount = 1)
    {
        await WaitForDestinationAsync(id, DestinationPhase.Connecting);
        await WaitForAsync(() => Launcher.DestinationProcesses.Count >= processCount);
    }

    public async Task WaitForMediaMtxCountAsync(int count) => await WaitForAsync(() => Launcher.MediaMtxProcesses.Count >= count);

    public async Task WaitForAsync(Func<bool> condition, TimeSpan? step = null)
    {
        // Generous, because a busy machine (a game running, a shared CI runner) can stall these tests for seconds;
        // a test whose condition is met doesn't wait at all.
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!condition())
        {
            Time.Advance(step ?? TimeSpan.FromMilliseconds(50));
            await Task.Delay(1, cts.Token);
        }
    }
}

internal sealed class FakeSecrets : ISecretStore
{
    private readonly ConcurrentDictionary<string, string> _values = new(StringComparer.Ordinal);
    public string? LoadWarning => null;
    public event EventHandler<string>? Changed;
    public string? Get(string name) => _values.GetValueOrDefault(name);
    public bool Has(string name) => _values.ContainsKey(name);
    public void Set(string name, string? value)
    {
        if (string.IsNullOrEmpty(value)) _values.TryRemove(name, out _); else _values[name] = value;
        Changed?.Invoke(this, name);
    }
}

internal sealed class FakeTools(bool ready) : IToolLocator
{
    public string? MediaMtxPath => IsReady ? "mediamtx.exe" : null;
    public string? FfmpegPath => IsReady && !ForceMissingFfmpeg ? FfmpegPathOverride : null;
    public string? FfprobePath => IsReady ? "ffprobe.exe" : null;
    public string? FfmpegPathOverride { get; set; } = "ffmpeg.exe";
    public bool ForceMissingFfmpeg { get; set; }
    public bool IsReady { get; private set; } = ready;
    public event EventHandler? Changed;
    public void SetReady() { IsReady = true; Changed?.Invoke(this, EventArgs.Empty); }
    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}

internal sealed class FakeMediaMtxApi : IMediaMtxApi
{
    private readonly Lock _usersGate = new();
    private readonly List<string> _usersSent = [];
    private int _usersAttempts;
    private int _usersFailuresLeft;
    private int _calls;
    private int _verticalCalls;
    public IngestInfo? Live { get; set; }

    /// <summary>TikTok's own picture from the built-in engine, as the relay receives it.</summary>
    public IngestInfo? Vertical { get; set; }
    public bool Throw { get; set; }
    public int Calls => Volatile.Read(ref _calls);
    public int VerticalCalls => Volatile.Read(ref _verticalCalls);

    /// <summary>Each list of who may send and read that the running relay took, as sent, oldest first.</summary>
    public string[] UsersSent { get { lock (_usersGate) return [.. _usersSent]; } }

    /// <summary>How many times the engine tried to give the running relay a new list.</summary>
    public int UsersAttempts { get { lock (_usersGate) return _usersAttempts; } }

    /// <summary>The relay refuses the next <paramref name="count"/> lists, as if its control port didn't answer.</summary>
    public void FailNextUsersUpdates(int count) { lock (_usersGate) _usersFailuresLeft = count; }

    public Task<IngestInfo?> GetPathAsync(MediaMtxConfigDocument config, string apiPassword, string path, CancellationToken cancellationToken)
    {
        var vertical = path == MediaMtxConfig.VerticalPath;
        if (vertical) Interlocked.Increment(ref _verticalCalls); else Interlocked.Increment(ref _calls);
        if (Throw) throw new HttpRequestException("api failed");
        return Task.FromResult(vertical ? Vertical : Live);
    }

    public Task SetUsersAsync(MediaMtxConfigDocument config, string apiPassword, CancellationToken cancellationToken)
    {
        lock (_usersGate)
        {
            _usersAttempts++;
            if (_usersFailuresLeft > 0)
            {
                _usersFailuresLeft--;
                return Task.FromException(new HttpRequestException("api failed"));
            }

            _usersSent.Add(MediaMtxApi.UsersPatch(config));
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// The built-in engine's TikTok picture: once started, it reaches the relay (unless <see cref="Arrives"/> is false).
/// It notes how many FFmpeg processes had started by each stop, to show re-encodes never run next to it.
/// </summary>
internal sealed class FakeVerticalPictureEngine(FakeMediaMtxApi api, ScriptedProcessLauncher launcher) : IVerticalPictureEngine
{
    private readonly Lock _gate = new();
    private readonly List<VerticalPicturePlan> _starts = [];
    private readonly List<int> _processesAtStop = [];
    public bool Accept { get; set; } = true;
    public bool Arrives { get; set; } = true;
    public bool On { get; private set; }
    public List<VerticalPicturePlan> Starts { get { lock (_gate) return [.. _starts]; } }
    public List<int> ProcessesAtStop { get { lock (_gate) return [.. _processesAtStop]; } }

    public Task<bool> StartAsync(VerticalPicturePlan plan, CancellationToken cancellationToken)
    {
        lock (_gate) _starts.Add(plan);
        if (!Accept) return Task.FromResult(false);
        On = true;
        if (Arrives) api.Vertical = new IngestInfo("H264", plan.Width, plan.Height, "MPEG-4 Audio", 1024);
        return Task.FromResult(true);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        lock (_gate) _processesAtStop.Add(launcher.DestinationProcesses.Count);
        On = false;
        api.Vertical = null;
        return Task.CompletedTask;
    }
}

internal sealed class ScriptedProcessLauncher : IProcessLauncher
{
    // Each destination starts FFmpeg from its own task, so processes can be started at the same moment.
    private readonly Lock _gate = new();
    private readonly List<FakeChildProcess> _processes = [];
    private int _nextId = 100;
    public Exception? ThrowForMediaMtx { get; set; }
    public Exception? ThrowForDestination { get; set; }
    public Dictionary<string, int> EncoderProbeExitCodes { get; } = new(StringComparer.Ordinal);
    public volatile bool HoldProbes;
    public List<FakeChildProcess> Processes
    {
        get
        {
            lock (_gate) return [.. _processes];
        }
    }
    public List<FakeChildProcess> MediaMtxProcesses => Processes.Where(p => p.Kind == FakeProcessKind.MediaMtx).ToList();
    public List<FakeChildProcess> DestinationProcesses => Processes.Where(p => p.Kind == FakeProcessKind.Destination).ToList();
    public List<FakeChildProcess> ProbeProcesses => Processes.Where(p => p.Kind == FakeProcessKind.Probe).ToList();

    public IChildProcess Start(string fileName, IEnumerable<string> arguments, string workingDirectory)
    {
        var args = arguments.ToArray();
        var kind = fileName.Contains("mediamtx", StringComparison.OrdinalIgnoreCase)
            ? FakeProcessKind.MediaMtx
            : args.Any(a => a.Contains("testsrc2", StringComparison.OrdinalIgnoreCase)) ? FakeProcessKind.Probe : FakeProcessKind.Destination;
        if (kind == FakeProcessKind.MediaMtx && ThrowForMediaMtx is not null) throw ThrowForMediaMtx;
        if (kind == FakeProcessKind.Destination && ThrowForDestination is not null) throw ThrowForDestination;
        var process = new FakeChildProcess(Interlocked.Increment(ref _nextId), kind, fileName, args, workingDirectory);
        lock (_gate) _processes.Add(process);
        if (kind == FakeProcessKind.Probe)
        {
            var encoder = args.SkipWhile(a => a != "-c:v").Skip(1).FirstOrDefault() ?? "libx264";
            if (!HoldProbes) process.TriggerExit(EncoderProbeExitCodes.GetValueOrDefault(encoder, encoder == "libx264" ? 0 : 1));
        }
        return process;
    }
}

internal enum FakeProcessKind { MediaMtx, Destination, Probe }

internal sealed class FakeChildProcess : IChildProcess
{
    private readonly TaskCompletionSource _exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly PushStream _stdout = new();
    private readonly PushStream _stderr = new();
    private readonly RecordingInputStream _stdin = new();

    public FakeChildProcess(int id, FakeProcessKind kind, string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
    {
        Id = id;
        Kind = kind;
        FileName = fileName;
        Arguments = arguments;
        WorkingDirectory = workingDirectory;
        StandardOutput = new StreamReader(_stdout);
        StandardError = new StreamReader(_stderr);
        StandardInput = new StreamWriter(_stdin) { AutoFlush = true };
    }

    public FakeProcessKind Kind { get; }
    public string FileName { get; }
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>The folder the process was started in.</summary>
    public string? WorkingDirectory { get; }
    public int Id { get; }
    public int ExitCode { get; private set; }
    public bool HasExited { get; private set; }
    public bool Killed { get; private set; }
    public bool QuitRequested => _stdin.Text.Contains('q');

    // The target is the last argument. Searching every argument for a short key can also hit the relay's random password.
    public bool SendsToKey(string key) => Arguments.Count > 0 && Arguments[^1].EndsWith("/" + key, StringComparison.Ordinal);
    public StreamReader StandardOutput { get; }
    public StreamReader StandardError { get; }
    public StreamWriter StandardInput { get; }
    public Process? InnerProcess => null;
    public void PushStdOut(string line) => _stdout.PushLine(line);
    public void PushStdErr(string line) => _stderr.PushLine(line);
    public void TriggerExit(int code = 1)
    {
        ExitCode = code;
        HasExited = true;
        _stdout.Complete();
        _stderr.Complete();
        _exit.TrySetResult();
    }
    public async Task WaitForExitAsync(CancellationToken cancellationToken)
    {
        await _exit.Task.WaitAsync(cancellationToken);
    }
    public void Kill(bool entireProcessTree)
    {
        Killed = true;
        TriggerExit(-1);
    }
    public void Dispose()
    {
        StandardOutput.Dispose();
        StandardError.Dispose();
        StandardInput.Dispose();
    }
}

internal sealed class PushStream : Stream
{
    private readonly Channel<byte[]> _chunks = Channel.CreateUnbounded<byte[]>();
    private byte[]? _current;
    private int _offset;
    public void PushLine(string line) => _chunks.Writer.TryWrite(System.Text.Encoding.UTF8.GetBytes(line + Environment.NewLine));
    public void Complete() => _chunks.Writer.TryComplete();
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        while (_current is null || _offset >= _current.Length)
        {
            if (!await _chunks.Reader.WaitToReadAsync(cancellationToken)) return 0;
            if (_chunks.Reader.TryRead(out _current)) _offset = 0;
        }
        var n = Math.Min(buffer.Length, _current.Length - _offset);
        _current.AsMemory(_offset, n).CopyTo(buffer);
        _offset += n;
        return n;
    }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

internal sealed class RecordingInputStream : Stream
{
    private readonly MemoryStream _inner = new();
    public string Text => System.Text.Encoding.UTF8.GetString(_inner.ToArray());
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => _inner.Length;
    public override long Position { get => _inner.Position; set => _inner.Position = value; }
    public override void Flush() { }
    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => _inner.SetLength(value);
    public override void Write(byte[] buffer, int offset, int count) => _inner.Write(buffer, offset, count);
}

internal sealed class ListLogger<T> : ILogger<T>
{
    public ConcurrentQueue<string> Events { get; } = new();
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Events.Enqueue(formatter(state, exception) + (exception is null ? "" : "\n" + exception.Message));
}

/// <summary>
/// A made-up home network: computer names and their addresses, this PC's address, and whether the relay's port is
/// free. Nothing listens or looks anything up for real.
/// </summary>
internal sealed class FakeLan
{
    private readonly ConcurrentDictionary<string, System.Net.IPAddress[]> _names = new(StringComparer.OrdinalIgnoreCase);
    public ConcurrentQueue<string> Lookups { get; } = new();
    public ConcurrentQueue<System.Net.IPAddress> ListenChecks { get; } = new();
    public ConcurrentQueue<System.Net.IPAddress?> RouteQuestions { get; } = new();
    public System.Net.IPAddress? ThisPc { get; set; } = System.Net.IPAddress.Parse("192.168.1.10");
    public bool PortFree { get; set; } = true;

    /// <summary>When set, name lookups wait for it (to see what happens before her other PC is found).</summary>
    public TaskCompletionSource? Hold { get; set; }

    public void SetName(string name, params string[] addresses) => _names[name] = [.. addresses.Select(System.Net.IPAddress.Parse)];

    public async Task<System.Net.IPAddress[]> ResolveAsync(string name, CancellationToken cancellationToken)
    {
        Lookups.Enqueue(name);
        if (Hold is { } hold) await hold.Task.WaitAsync(cancellationToken);
        return _names.TryGetValue(name, out var addresses) ? addresses : throw new System.Net.Sockets.SocketException(11001);
    }

    public System.Net.IPAddress? LocalAddressToward(System.Net.IPAddress? remote)
    {
        RouteQuestions.Enqueue(remote);
        return ThisPc;
    }

    public bool CanListen(System.Net.IPAddress address, int port)
    {
        ListenChecks.Enqueue(address);
        return PortFree;
    }
}

/// <summary>Windows' check of a platform's secure server, answering what the test says.</summary>
internal sealed class FakeSecureCheck : ISecureConnectionCheck
{
    public ConcurrentQueue<(string Host, int Port)> Calls { get; } = new();
    public SecureConnectionResult Result { get; set; } = new(SecureConnectionOutcome.Ok);
    public Exception? Throw { get; set; }

    public Task<SecureConnectionResult> CheckAsync(string host, int port, CancellationToken cancellationToken)
    {
        Calls.Enqueue((host, port));
        return Throw is null ? Task.FromResult(Result) : Task.FromException<SecureConnectionResult>(Throw);
    }
}

/// <summary>FFmpeg's list of trusted certificate authorities: answers what the test says, and counts refreshes.</summary>
internal sealed class FakeTrustedRoots(string? path) : ITrustedRootsFile
{
    private int _refreshes;
    private string? _path = path;
    private Exception? _throw;
    public int Refreshes => Volatile.Read(ref _refreshes);

    /// <summary>What the next refreshes return: null when the list couldn't be made.</summary>
    public string? ListPath { get => Volatile.Read(ref _path); set => Volatile.Write(ref _path, value); }

    /// <summary>When set, the next refreshes throw it.</summary>
    public Exception? Throw { get => Volatile.Read(ref _throw); set => Volatile.Write(ref _throw, value); }

    public string? Refresh()
    {
        Interlocked.Increment(ref _refreshes);
        return Throw is { } exception ? throw exception : ListPath;
    }
}

/// <summary>The stream's title, held back until the test answers (or fails) it, so the recording's start can be watched while it waits.</summary>
internal sealed class HeldTitle : IStreamRecordingTitle
{
    private readonly TaskCompletionSource<string?> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _asked = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when the recording starts waiting for the title.</summary>
    public Task Asked => _asked.Task;

    public void Answer(string? title) => _answer.TrySetResult(title);

    public void Fail(Exception error) => _answer.TrySetException(error);

    public Task<string?> ReadAsync(CancellationToken cancellationToken = default)
    {
        _asked.TrySetResult();
        return _answer.Task.WaitAsync(cancellationToken);
    }
}

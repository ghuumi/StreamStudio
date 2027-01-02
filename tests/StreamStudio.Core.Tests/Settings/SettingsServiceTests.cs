using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Storage;

namespace StreamStudio.Core.Tests.Settings;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-settings-" + Guid.NewGuid().ToString("N"));
    private AppPaths Paths => AppPaths.ForRoot(_root);
    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

    [Fact]
    public void NormalizesDestinationsAndPorts()
    {
        var paths = Paths; paths.EnsureCreated();
        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);
        var seen = 0;
        service.Changed += (_, _) =>
        {
            Assert.Equal(27645, service.Current.Overlay.Port);
            seen++;
        };
        var next = service.Update(s =>
        {
            s.Overlay.Port = 27645;
            s.Obs.Host = "";
            s.Obs.Port = 999999;
            s.Relay.IngestPort = 1;
            s.Relay.ObsVideoBitrateKbps = 1;
            s.Destinations = [new DestinationSettings { Id = "twitch", DisplayName = "wrong", Kind = DestinationKind.Custom, ServerUrl = " rtmp://x " }, new DestinationSettings { Id = "unknown" }, new DestinationSettings { Id = "twitch" }];
        });
        Assert.Equal(1, seen);
        Assert.Equal(["twitch", "tiktok", "youtube", "kick", "custom1", "custom2"], next.Destinations.Select(d => d.Id).ToArray());
        Assert.Equal("Twitch", next.Destinations[0].DisplayName);
        Assert.Equal(DestinationKind.Twitch, next.Destinations[0].Kind);
        Assert.Equal("rtmp://x", next.Destinations[0].ServerUrl);
        Assert.Equal(1024, next.Relay.IngestPort);
        Assert.Equal(500, next.Relay.ObsVideoBitrateKbps);
        Assert.Equal(65535, next.Obs.Port);
        Assert.Equal("127.0.0.1", next.Obs.Host);
        Assert.True(File.Exists(paths.SettingsFile));
    }

    [Fact]
    public void Recording_cleanup_defaults_off_and_damaged_limits_return_to_safe_values()
    {
        var defaults = new SettingsService(Paths, NullLogger<SettingsService>.Instance).Current.StreamRecording;
        Assert.False(defaults.AutoCleanup);
        Assert.Equal(StreamRecordingSettings.DefaultCleanupAgeDays, defaults.CleanupAgeDays);
        Assert.Equal(StreamRecordingSettings.DefaultMaxStorageGb, defaults.MaxStorageGb);

        var normalized = SettingsService.Normalize(new AppSettings
        {
            StreamRecording = new StreamRecordingSettings
            {
                AutoCleanup = true,
                CleanupAgeDays = 0,
                MaxStorageGb = int.MaxValue,
            },
        }).StreamRecording;

        Assert.True(normalized.AutoCleanup);
        Assert.Equal(StreamRecordingSettings.DefaultCleanupAgeDays, normalized.CleanupAgeDays);
        Assert.Equal(StreamRecordingSettings.DefaultMaxStorageGb, normalized.MaxStorageGb);
    }

    [Fact]
    public void CorruptSettingsUsesBackupAndMovesBadFileAside()
    {
        var paths = Paths; paths.EnsureCreated();
        JsonFile.Save(paths.SettingsFile, new AppSettings { FirstRunCompleted = true });
        File.Copy(paths.SettingsFile, paths.SettingsFile + ".bak");
        File.WriteAllText(paths.SettingsFile, "{not-json");
        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);
        Assert.True(service.Current.FirstRunCompleted);
        Assert.Contains("restored", service.LoadWarning);
        Assert.Contains(Directory.EnumerateFiles(paths.RoamingRoot), p => Path.GetFileName(p).StartsWith("settings.json.corrupt-", StringComparison.Ordinal));
    }

    [Fact]
    public void A_damaged_settings_file_without_a_backup_starts_with_defaults_and_says_where_the_damaged_copy_is()
    {
        var paths = Paths; paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, "{not-json");

        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);

        Assert.False(service.Current.FirstRunCompleted);
        Assert.Matches(@"^Your settings file was damaged, so Stream Studio started with default settings\. The damaged file was kept as settings\.json\.corrupt-\d{8}-\d{6}\.$", service.LoadWarning);
    }

    [Fact]
    public void Each_change_is_written_before_listeners_hear_about_it()
    {
        var paths = Paths; paths.EnsureCreated();
        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);
        string? onDisk = null;
        service.Changed += (sender, _) =>
        {
            Assert.Same(service, sender);
            onDisk = File.ReadAllText(paths.SettingsFile);
        };

        service.Update(s => s.Overlay.Port = 27645);

        Assert.Contains("\"port\": 27645", onDisk);
    }

    [Fact]
    public void SceneAndSourceShortcutsAreSavedTidyAndKeepTheExactNames()
    {
        var paths = Paths; paths.EnsureCreated();
        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);

        service.Update(s =>
        {
            s.Hotkeys.GoLive = "F13";
            s.Hotkeys.Scenes = new() { ["Just Chatting"] = " F14 ", ["just chatting"] = "F15", ["Blank"] = " ", [""] = "F16" };
            s.Hotkeys.Sources = new()
            {
                ["Just Chatting"] = new() { ["Camera"] = "F17", ["camera"] = " F18 ", ["Cleared"] = "" },
                ["Nothing set"] = new() { ["Camera"] = " " },
                [""] = new() { ["Camera"] = "F19" },
            };
        });
        var reloaded = new SettingsService(paths, NullLogger<SettingsService>.Instance).Current.Hotkeys;

        Assert.Equal("F13", reloaded.GoLive);
        Assert.Equal(new Dictionary<string, string> { ["Just Chatting"] = "F14", ["just chatting"] = "F15" }, reloaded.Scenes);
        Assert.Equal(["Just Chatting"], reloaded.Sources.Keys.ToArray());
        Assert.Equal(new Dictionary<string, string> { ["Camera"] = "F17", ["camera"] = "F18" }, reloaded.Sources["Just Chatting"]);
    }

    [Fact]
    public void DamagedShortcutsInTheSettingsFileDontStopItLoading()
    {
        var paths = Paths; paths.EnsureCreated();
        JsonFile.Save(paths.SettingsFile, new AppSettings { FirstRunCompleted = true });
        var json = JsonNode.Parse(File.ReadAllText(paths.SettingsFile))!.AsObject();
        Assert.True(json.ContainsKey("hotkeys"));
        json["hotkeys"] = JsonNode.Parse("""{"muteMic":"F13","scenes":null,"sources":{"A":null,"B":{"Cam":null,"Mic":"F14"}}}""");
        File.WriteAllText(paths.SettingsFile, json.ToJsonString());

        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);

        Assert.Null(service.LoadWarning);
        Assert.True(service.Current.FirstRunCompleted);
        Assert.Equal("F13", service.Current.Hotkeys.MuteMic);
        Assert.Empty(service.Current.Hotkeys.Scenes);
        Assert.Equal(["B"], service.Current.Hotkeys.Sources.Keys.ToArray());
        Assert.Equal(new Dictionary<string, string> { ["Mic"] = "F14" }, service.Current.Hotkeys.Sources["B"]);
    }

    [Theory]
    [InlineData("true", CloseWindowAction.Ask)]
    [InlineData("false", CloseWindowAction.Quit)]
    [InlineData(null, CloseWindowAction.Ask)]
    public void TheOldCloseToTraySwitchBecomesTheCloseWindowChoice(string? closeToTray, CloseWindowAction expected)
    {
        var paths = Paths; paths.EnsureCreated();
        var json = new JsonObject { ["schemaVersion"] = 1, ["firstRunCompleted"] = true, ["closeToTrayHintShown"] = true };
        if (closeToTray is not null)
        {
            json["closeToTray"] = bool.Parse(closeToTray);
        }

        File.WriteAllText(paths.SettingsFile, json.ToJsonString());

        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);

        Assert.Null(service.LoadWarning);
        Assert.Equal(expected, service.Current.CloseWindow);
        Assert.Null(service.Current.CloseToTray);
        Assert.True(service.Current.CloseToTrayHintShown);
        Assert.True(service.Current.Obs.CloseObsOnQuit);

        // Once saved, the old switch is gone, so the one-time question is never asked again after it's answered.
        service.Update(s => s.CloseWindow = CloseWindowAction.Tray);
        var saved = JsonNode.Parse(File.ReadAllText(paths.SettingsFile))!.AsObject();
        Assert.False(saved.ContainsKey("closeToTray"));
        Assert.Equal("tray", saved["closeWindow"]!.GetValue<string>());
        Assert.Equal(CloseWindowAction.Tray, new SettingsService(paths, NullLogger<SettingsService>.Instance).Current.CloseWindow);
    }

    [Fact]
    public void AChosenCloseWindowWinsOverALeftoverOldSwitch()
    {
        var paths = Paths; paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, """{"schemaVersion":1,"closeToTray":false,"closeWindow":"tray","obs":{"closeObsOnQuit":false}}""");

        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);

        Assert.Equal(CloseWindowAction.Tray, service.Current.CloseWindow);
        Assert.False(service.Current.Obs.CloseObsOnQuit);
    }

    [Fact]
    public void AnUnknownCloseWindowValueAsksAgain()
    {
        var paths = Paths; paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, """{"schemaVersion":1,"closeWindow":7}""");

        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);

        Assert.Equal(CloseWindowAction.Ask, service.Current.CloseWindow);
    }

    [Fact]
    public void AutomaticAppUpdatesDefaultOnForOldSettingsAndCanBeSwitchedOff()
    {
        var paths = Paths; paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, """{"schemaVersion":1,"firstRunCompleted":true}""");

        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);
        Assert.True(service.Current.AutomaticUpdates);
        Assert.True(SettingsService.IsRecorded(["automaticUpdates"]));

        service.Update(s => s.AutomaticUpdates = false);
        Assert.False(new SettingsService(paths, NullLogger<SettingsService>.Instance).Current.AutomaticUpdates);
    }

    [Fact]
    public void SnapIntoPlaceIsOnByDefaultAndRemembered()
    {
        var paths = Paths; paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, """{"schemaVersion":1,"editor":null}""");

        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);
        Assert.True(service.Current.Editor.Snap);
        Assert.True(service.Current.Editor.KeepShape);

        service.Update(s => s.Editor.Snap = false);
        service.Update(s => s.Editor.KeepShape = false);
        var reloaded = new SettingsService(paths, NullLogger<SettingsService>.Instance).Current.Editor;
        Assert.False(reloaded.Snap);
        Assert.False(reloaded.KeepShape);
    }

    [Fact]
    public void EditorSettingsFromAnOlderVersionKeepTheShape()
    {
        var paths = Paths; paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, """{"schemaVersion":1,"editor":{"snap":false}}""");

        var editor = new SettingsService(paths, NullLogger<SettingsService>.Instance).Current.Editor;
        Assert.False(editor.Snap);
        Assert.True(editor.KeepShape);
    }

    [Fact]
    public void TheChatPanelStartsOpenAndRemembersWhatSheChose()
    {
        var paths = Paths; paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, """{"schemaVersion":1,"chatPanel":null}""");

        var service = new SettingsService(paths, NullLogger<SettingsService>.Instance);
        Assert.False(service.Current.ChatPanel.Collapsed);
        Assert.Empty(service.Current.ChatPanel.DismissedNotes);

        service.Update(s =>
        {
            s.ChatPanel.Collapsed = true;
            s.ChatPanel.DismissedNotes.Add(DestinationSettings.TikTokId);
        });
        var reloaded = new SettingsService(paths, NullLogger<SettingsService>.Instance).Current.ChatPanel;
        Assert.True(reloaded.Collapsed);
        Assert.Equal([DestinationSettings.TikTokId], reloaded.DismissedNotes);
    }

    [Fact]
    public void DismissedChatNotesAreTidiedWhenRead()
    {
        var paths = Paths; paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, """{"schemaVersion":1,"chatPanel":{"collapsed":true,"dismissedNotes":["tiktok","","tiktok"," ",null,"kick","TikTok"]}}""");

        var panel = new SettingsService(paths, NullLogger<SettingsService>.Instance).Current.ChatPanel;
        Assert.True(panel.Collapsed);
        Assert.Equal(["tiktok", "kick", "TikTok"], panel.DismissedNotes);

        File.WriteAllText(paths.SettingsFile, """{"schemaVersion":1,"chatPanel":{"dismissedNotes":null}}""");
        Assert.Empty(new SettingsService(paths, NullLogger<SettingsService>.Instance).Current.ChatPanel.DismissedNotes);
    }
}

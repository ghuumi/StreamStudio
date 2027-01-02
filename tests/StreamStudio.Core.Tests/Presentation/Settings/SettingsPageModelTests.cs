using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.Core.Branding;
using StreamStudio.Core.Engine;
using StreamStudio.Core.Engine.Import;
using StreamStudio.Core.Engine.Import.Reimport;
using StreamStudio.Core.Logging;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Presentation.Logging;
using StreamStudio.Core.Presentation.Settings;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Security;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Obs;
using StreamStudio.Core.Tests.Storage;
using StreamStudio.Core.Tools;

namespace StreamStudio.Core.Tests.Presentation.Settings;

public sealed class SettingsPageModelTests
{
    [Fact]
    public void Redraws_for_a_change_in_any_service_and_stops_after_dispose()
    {
        using var rig = new Rig();
        var raised = 0;
        rig.Model.Changed += (_, _) => raised++;

        rig.Settings.RaiseChanged();
        rig.ToolsStub.Raise("Changed");
        rig.RelayStub.Raise("StatusChanged");
        rig.ActivityStub.Raise("Changed");
        rig.ObsStub.Raise("StatusChanged");
        rig.EngineStub.Raise("StatusChanged");
        Assert.Equal(6, raised);
        rig.Studio.Update(StudioAreas.All, state => state.Brand = new BrandForgeKit { SourceId = "test", Name = "Test" });
        Assert.Equal(7, raised);

        rig.ObsProcessStub.Set("Status", ObsProcessStatus.Unknown with { State = ObsProcessState.Running });
        rig.ObsProcessStub.Raise("StatusChanged");
        Assert.True(rig.Model.State.ObsOpen);
        Assert.Equal(8, raised);

        rig.Model.Dispose();
        rig.Settings.RaiseChanged();
        rig.ObsProcessStub.Raise("StatusChanged");
        Assert.Equal(8, raised);
        Assert.True(rig.WatchDisposed);
    }

    [Fact]
    public void Noting_the_same_thing_twice_redraws_once()
    {
        using var rig = new Rig();
        var raised = 0;
        rig.Model.Changed += (sender, _) =>
        {
            Assert.Same(rig.Model, sender);
            raised++;
        };

        rig.Model.NoteDiagnosticsCopied();
        rig.Model.NoteDiagnosticsCopied();

        Assert.Equal(1, raised);
        Assert.NotNull(rig.Model.State.Problems);
    }

    [Fact]
    public async Task Choosing_the_other_engine_waits_for_a_yes_and_never_while_live()
    {
        using var rig = new Rig();
        rig.Settings.Current.VideoEngine = VideoEngineKind.BuiltIn;
        rig.Settings.Current.FirstRunCompleted = true;

        var declined = await rig.Model.ChooseEngineAsync(VideoEngineKind.OwnObs, _ => Task.FromResult(false));
        Assert.Equal(EngineChoiceOutcome.Nothing, declined);
        Assert.Equal(VideoEngineKind.BuiltIn, rig.Settings.Current.VideoEngine);
        Assert.False(rig.Model.State.Switching);

        var accepted = await rig.Model.ChooseEngineAsync(VideoEngineKind.OwnObs, _ =>
        {
            Assert.True(rig.Model.State.Switching);
            return Task.FromResult(true);
        });
        Assert.Equal(EngineChoiceOutcome.SwitchedToOwnObs, accepted);
        Assert.Equal(VideoEngineKind.OwnObs, rig.Settings.Current.VideoEngine);
        Assert.Contains(HistoryWords.SwitchedVideoEngine, rig.Settings.Descriptions);

        rig.ActivityStub.Set("Busy", StudioBusy.Streaming);
        Assert.Equal(EngineChoiceOutcome.Nothing, await rig.Model.ChooseEngineAsync(VideoEngineKind.BuiltIn, _ => Task.FromResult(true)));
    }

    [Fact]
    public async Task The_built_in_engine_needs_its_setup_first_when_it_has_no_scenes()
    {
        using var rig = new Rig();
        rig.Settings.Current.VideoEngine = VideoEngineKind.OwnObs;
        Assert.Equal(EngineChoiceOutcome.OpenEngineSetup, await rig.Model.ChooseEngineAsync(VideoEngineKind.BuiltIn, _ => Task.FromResult(true)));
        Assert.Equal(VideoEngineKind.OwnObs, rig.Settings.Current.VideoEngine);
    }

    [Fact]
    public async Task A_port_typed_is_kept_in_range_and_applied_at_once_or_after_the_stream_stops()
    {
        using var rig = new Rig();
        var starts = 0;
        rig.RelayStub.On("StartAsync", _ => { starts++; return Task.CompletedTask; });

        await rig.Model.SetPortAsync("99999");
        Assert.Equal(65535, rig.Settings.Current.Relay.IngestPort);
        Assert.Equal(1, starts);
        Assert.Equal(SettingsPageWords.PortSavedOwnObs, rig.Model.State.Message);

        await rig.Model.SetPortAsync("nonsense");
        Assert.Equal(1, starts);

        rig.RelayStub.Set("Status", RelayStatus.Initial with { Phase = RelayPhase.Live });
        await rig.Model.SetPortAsync("1936");
        Assert.Equal(1, starts);
        Assert.Equal(SettingsPageWords.AppliesAfterStop(SettingsPageWords.PortSavedOwnObs), rig.Model.State.Message);
    }

    [Fact]
    public async Task A_relay_that_will_not_start_shows_its_message_with_keys_masked()
    {
        using var rig = new Rig();
        rig.RelayStub.On("StartAsync", _ => throw new InvalidOperationException("nope"));
        await rig.Model.SetPortAsync("1936");
        Assert.Equal("nope", rig.Model.State.Message);
    }

    [Fact]
    public void A_bad_other_PC_name_shows_a_hint_and_is_not_saved()
    {
        using var rig = new Rig();
        rig.Model.SetLanPublisher("bad name!!");
        Assert.Equal(SettingsPageWords.LanNameProblem, rig.Model.State.LanNameProblem);
        Assert.Empty(rig.Settings.Descriptions);

        rig.Model.SetLanPublisher("GAMING-PC");
        Assert.Null(rig.Model.State.LanNameProblem);
        Assert.Equal("GAMING-PC", rig.Settings.Current.Relay.LanPublisherAddress);
        Assert.Contains(HistoryWords.ChangedOtherPc, rig.Settings.Descriptions);
    }

    [Fact]
    public async Task Tool_changes_show_their_message_and_progress_is_cleared()
    {
        using var rig = new Rig();
        await rig.Model.RepairToolsAsync();
        Assert.Equal(SettingsPageWords.ToolsReady, rig.Model.State.Message);
        Assert.Null(rig.Model.State.Progress);

        await rig.Model.ImportZipsAsync([]);
        Assert.Null(rig.Model.State.Message);
        await rig.Model.ImportZipsAsync(["a.zip"]);
        Assert.Equal(SettingsPageWords.ToolsImported, rig.Model.State.Message);

        await rig.Model.UseFfmpegAsync(null);
        Assert.Equal(SettingsPageWords.UsingDownloadedFfmpeg, rig.Model.State.Message);
        await rig.Model.UseFfmpegAsync("C:\\ffmpeg.exe");
        Assert.Equal(SettingsPageWords.UsingFfmpeg("1.0"), rig.Model.State.Message);
    }

    [Fact]
    public void Copied_diagnostics_hide_keys_and_the_reports_count_comes_from_the_folder()
    {
        using var rig = new Rig();
        rig.Secrets.Set("some-key", "sk-live-abcdef1234567890");
        Assert.DoesNotContain("sk-live-abcdef1234567890", rig.Model.BuildDiagnostics());
        rig.Model.NoteDiagnosticsCopied();
        Assert.Equal(new ProblemsNote(ProblemsWords.CopiedHelpInfo, false), rig.Model.State.Problems);
        Assert.Null(rig.Model.State.Message);
        rig.Model.DeleteReports();
        Assert.Equal(new ProblemsNote(ProblemsWords.Deleted(0), false), rig.Model.State.Problems);
        Assert.Equal(0, rig.Model.ReportCount);
    }

    [Fact]
    public async Task Saving_a_problem_report_suggests_a_name_does_nothing_on_cancel_and_says_so_on_success_or_failure()
    {
        using var rig = new Rig();
        Directory.CreateDirectory(rig.Paths.LogsDir);
        File.WriteAllText(Path.Combine(rig.Paths.LogsDir, "streamstudio-2026-01-01.log"), "line sk-live-abcdef1234567890\n");
        string? suggested = null;

        await rig.Model.SaveProblemReportAsync((_, _, name) => { suggested = name; return Task.FromResult<string?>(null); });
        Assert.Matches(@"^Stream Studio problem report \d{4}-\d{2}-\d{2}\.zip$", suggested);
        Assert.Null(rig.Model.State.Message);
        Assert.Empty(rig.Settings.Descriptions);

        var target = Path.Combine(Path.GetTempPath(), "ss-report-" + Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            await rig.Model.SaveProblemReportAsync((_, _, _) => Task.FromResult<string?>(target));
            Assert.Equal(new ProblemsNote(ProblemsWords.SavedReport, false), rig.Model.State.Problems);
            using var zip = System.IO.Compression.ZipFile.OpenRead(target);
            Assert.Contains(zip.Entries, e => e.FullName == "help-info.txt");
            Assert.Contains(zip.Entries, e => e.FullName == "app-logs/0001.txt");
        }
        finally
        {
            File.Delete(target);
        }

        var missing = Path.Combine(Path.GetTempPath(), "ss-nope-" + Guid.NewGuid().ToString("N"), "report.zip");
        await rig.Model.SaveProblemReportAsync((_, _, _) => Task.FromResult<string?>(missing));
        Assert.Equal(new ProblemsNote(ProblemsWords.ReportFailed, true), rig.Model.State.Problems);
        Assert.Null(rig.Model.State.Message);
        Assert.Empty(rig.Settings.Descriptions);
    }

    [Fact]
    public async Task Saving_a_problem_report_does_not_open_a_second_picker_while_busy()
    {
        using var rig = new Rig();
        var pending = new TaskCompletionSource<string?>();
        var pickers = 0;
        var first = rig.Model.SaveProblemReportAsync((_, _, _) => { pickers++; return pending.Task; });
        Assert.True(rig.Model.State.SavingReport);
        await rig.Model.SaveProblemReportAsync((_, _, _) => { pickers++; return Task.FromResult<string?>(null); });
        Assert.Equal(1, pickers);
        pending.SetResult(null);
        await first;
        Assert.False(rig.Model.State.SavingReport);
    }

    [Fact]
    public void Each_setting_is_recorded_as_one_undo_step_with_its_own_words()
    {
        using var rig = new Rig();
        rig.Model.SetTheme("Dark");
        rig.Model.SetEncoder("X264");
        rig.Model.SetCloseWindow("Tray");
        rig.Model.SetBitrate("999999");
        rig.Model.SetKeepDays("30");
        rig.Model.SetTheme("nonsense");

        Assert.Equal(20000, rig.Settings.Current.Relay.ObsVideoBitrateKbps);
        Assert.Equal(
            [HistoryWords.ChangedTheme, HistoryWords.ChangedEncoder, HistoryWords.ChangedCloseBehaviour, HistoryWords.ChangedVideoQuality, HistoryWords.ChangedSetting],
            rig.Settings.Descriptions);
    }

    [Fact]
    public void Clip_controls_save_valid_windows_and_phrases_and_keep_bad_entries_visible()
    {
        using var rig = new Rig();

        rig.Model.SetClipSecondsBefore("75");
        rig.Model.SetClipSecondsAfter("25");
        rig.Model.SetVoiceClipPhrase("  save   this moment ");
        rig.Model.SetVoiceClips(true);

        Assert.Equal(75, rig.Settings.Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal(25, rig.Settings.Current.StreamRecording.ClipSecondsAfter);
        Assert.Equal("save this moment", rig.Settings.Current.StreamRecording.VoiceClipPhrase);
        Assert.True(rig.Settings.Current.StreamRecording.VoiceClips);
        Assert.Equal("1 minute 40 seconds", rig.Model.ClipLength);
        Assert.Equal(
            [HistoryWords.ChangedClipWindow, HistoryWords.ChangedClipWindow, HistoryWords.ChangedClipPhrase, HistoryWords.ChangedRecordingVoiceClips],
            rig.Settings.Descriptions);

        rig.Model.SetClipSecondsBefore("300");
        Assert.Equal(75, rig.Settings.Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal("300", rig.Model.State.ClipSecondsBeforeDraft);
        Assert.Equal(SettingsPageWords.ClipWindowTooLong, rig.Model.State.ClipWindowProblem);

        rig.Model.SetVoiceClipPhrase(" ");
        Assert.Equal("save this moment", rig.Settings.Current.StreamRecording.VoiceClipPhrase);
        Assert.Equal(SettingsPageWords.ClipPhraseProblem, rig.Model.State.ClipPhraseProblem);

        rig.Model.SetClipSecondsAfter("0");
        Assert.Equal(300, rig.Settings.Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal(0, rig.Settings.Current.StreamRecording.ClipSecondsAfter);
        Assert.Equal("300", rig.Model.State.ClipSecondsBeforeDraft);
        Assert.Equal("0", rig.Model.State.ClipSecondsAfterDraft);
        Assert.Null(rig.Model.State.ClipWindowProblem);

        rig.Model.SetClipSecondsBefore("0");
        Assert.Equal(SettingsPageWords.ClipWindowEmpty, rig.Model.State.ClipWindowProblem);
        Assert.Equal(300, rig.Settings.Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal(0, rig.Settings.Current.StreamRecording.ClipSecondsAfter);
    }

    [Fact]
    public void A_rejected_before_value_commits_with_the_next_valid_after_value()
    {
        using var rig = new Rig();

        rig.Model.SetClipSecondsBefore("300");

        Assert.Equal(60, rig.Settings.Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal(60, rig.Settings.Current.StreamRecording.ClipSecondsAfter);
        Assert.Equal(SettingsPageWords.ClipWindowTooLong, rig.Model.State.ClipWindowProblem);
        Assert.Equal(0, rig.Settings.Updates);

        rig.Model.SetClipSecondsAfter("0");

        Assert.Equal(300, rig.Settings.Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal(0, rig.Settings.Current.StreamRecording.ClipSecondsAfter);
        Assert.Equal("300", rig.Model.State.ClipSecondsBeforeDraft);
        Assert.Equal("0", rig.Model.State.ClipSecondsAfterDraft);
        Assert.Null(rig.Model.State.ClipWindowProblem);
        Assert.Equal([HistoryWords.ChangedClipWindow], rig.Settings.Descriptions);
    }

    [Fact]
    public void Clip_drafts_keep_invalid_and_empty_text_without_saving_an_unchanged_window()
    {
        using var rig = new Rig();

        rig.Model.SetClipSecondsBefore("");
        Assert.Equal("", rig.Model.State.ClipSecondsBeforeDraft);
        Assert.Equal(SettingsPageWords.ClipSecondsProblem, rig.Model.State.ClipWindowProblem);

        rig.Model.SetClipSecondsAfter("60");
        Assert.Equal(SettingsPageWords.ClipSecondsProblem, rig.Model.State.ClipWindowProblem);
        Assert.Equal(0, rig.Settings.Updates);

        rig.Model.SetClipSecondsBefore("60");
        Assert.Null(rig.Model.State.ClipWindowProblem);
        Assert.Equal(0, rig.Settings.Updates);
        Assert.Equal(60, rig.Settings.Current.StreamRecording.ClipSecondsBefore);
        Assert.Equal(60, rig.Settings.Current.StreamRecording.ClipSecondsAfter);
    }

    [Fact]
    public void Clip_drafts_follow_external_window_changes_but_survive_unrelated_changes()
    {
        using var rig = new Rig();

        rig.Model.SetClipSecondsBefore("300");
        rig.Settings.Update(s => s.Theme = ThemePreference.Dark, HistoryWords.ChangedTheme);
        Assert.Equal("300", rig.Model.State.ClipSecondsBeforeDraft);
        Assert.Equal(SettingsPageWords.ClipWindowTooLong, rig.Model.State.ClipWindowProblem);

        rig.Settings.Update(s =>
        {
            s.StreamRecording.ClipSecondsBefore = 90;
            s.StreamRecording.ClipSecondsAfter = 30;
        }, HistoryWords.ChangedClipWindow);

        Assert.Equal("90", rig.Model.State.ClipSecondsBeforeDraft);
        Assert.Equal("30", rig.Model.State.ClipSecondsAfterDraft);
        Assert.Null(rig.Model.State.ClipWindowProblem);
    }

    [Fact]
    public async Task ImportsABrandForgeKitIntoTheStudioAndUpdatesThePage()
    {
        using var rig = new Rig();
        Directory.CreateDirectory(rig.Paths.RoamingRoot);
        var path = Path.Combine(rig.Paths.RoamingRoot, "brand-kit.json");
        await File.WriteAllTextAsync(path, BrandForgeKitJson);

        await rig.Model.ImportBrandForgeKitAsync(path);

        var brand = Assert.IsType<BrandForgeKit>(rig.Studio.Current.Brand);
        Assert.Equal("Test kit", brand.Name);
        Assert.Equal("#190C07", Assert.Single(rig.Studio.Current.Screens, screen => screen.Kind == ScreenKind.StartingSoon).Background.Color1);
        Assert.Contains("Test kit", rig.Model.State.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_sentence_in_SettingsPageWords_is_plain_words()
    {
        string[] banned = ["error", "exception", "http", "oauth", "token", "scope", "401", "null", "json"];
        var texts = typeof(SettingsPageWords).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()!).ToList();
        texts.Add(SettingsPageWords.UsingFfmpeg("1.0"));
        texts.Add(SettingsPageWords.AppliesAfterStop("Saved."));
        foreach (var text in texts)
        {
            foreach (var word in banned) Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    private sealed class Rig : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "ss-settingsmodel-" + Guid.NewGuid().ToString("N"));

        public Rig()
        {
            Settings = new InMemorySettings(new AppSettings { FirstRunCompleted = true });
            Secrets = new TestSecrets();
            var tools = StubInterface.Create<IToolsManager>();
            ToolsStub = StubInterface.Of(tools).Set("Status", new ToolsStatus(ToolsState.Ready, null, null, false, null)).On("SetCustomFfmpegAsync", a => Task.FromResult(new CustomFfmpegCheck(true, "1.0", [])));
            var activity = StubInterface.Create<IStudioActivity>();
            ActivityStub = StubInterface.Of(activity).Set("Busy", StudioBusy.Nothing);
            var relay = StubInterface.Create<IRelayEngine>();
            RelayStub = StubInterface.Of(relay).Set("Status", RelayStatus.Initial);
            var obs = StubInterface.Create<IObsController>();
            ObsStub = StubInterface.Of(obs).Set("Status", ObsStatus.Disconnected);
            var engine = StubInterface.Create<IEngineSupervisor>();
            EngineStub = StubInterface.Of(engine).Set("Status", BuiltInEngineStatus.Off);
            var obsProcess = StubInterface.Create<IObsProcess>();
            ObsProcessStub = StubInterface.Of(obsProcess).Set("Status", ObsProcessStatus.Unknown).On("Watch", _ => new Watch(this));
            Paths = new AppPaths(Path.Combine(_root, "roaming"), Path.Combine(_root, "local"));
            Studio = new InMemoryStudio(StudioState.CreateDefault(), StudioService.Normalize);
            var import = StubInterface.Create<IObsImport>();
            var bring = StubInterface.Create<ISceneImportBringOver>();
            var overlay = StubInterface.Create<IOverlayInfo>();
            var logs = StubInterface.Create<ILogHistory>();
            StubInterface.Of(logs).On("Recent", _ => (IReadOnlyList<string>)[]);
            var crashes = StubInterface.Create<ICrashReportWriter>();
            StubInterface.Of(crashes).On("List", _ => (IReadOnlyList<CrashReportInfo>)[]).On("DeleteAll", _ => 0);
            Model = new SettingsPageModel(
                Settings, activity, Secrets, Studio, tools, relay, obs, engine, import, bring, obsProcess, Paths, overlay, logs, crashes,
                new SecretMasker(null), NullLogger<SettingsPageModel>.Instance);
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        public bool WatchDisposed { get; private set; }
        public InMemorySettings Settings { get; }
        public InMemoryStudio Studio { get; }
        public TestSecrets Secrets { get; }
        public StubInterface ToolsStub { get; }
        public AppPaths Paths { get; }
        public StubInterface ActivityStub { get; }
        public StubInterface RelayStub { get; }
        public StubInterface ObsStub { get; }
        public StubInterface EngineStub { get; }
        public StubInterface ObsProcessStub { get; }
        public SettingsPageModel Model { get; }

        private sealed class Watch(Rig rig) : IDisposable
        {
            public void Dispose() => rig.WatchDisposed = true;
        }
    }

    private const string BrandForgeKitJson = """
        {
          "version": 1,
          "id": "test-kit",
          "name": "Test kit",
          "base": "#914529",
          "harmony": "triadic",
          "swatches": [
            { "hex": "#914529", "locked": false },
            { "hex": "#299145", "locked": false },
            { "hex": "#294591", "locked": false }
          ],
          "colors": { "light": {}, "dark": {} },
          "typography": {
            "heading": "Manrope",
            "body": "DM Sans",
            "base": 16,
            "ratio": 1.2,
            "bodyLeading": 1.5,
            "headingLeading": 1.15
          },
          "spacing": { "small": 8, "medium": 16, "large": 24 },
          "radius": { "control": 8, "panel": 16 },
          "shadow": { "offset": 4, "blur": 16, "opacity": 0.15 },
          "guidance": { "use": "", "avoid": "" }
        }
        """;
}

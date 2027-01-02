using Microsoft.Extensions.Logging;
using StreamStudio.Core.History;
using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Shallot;

/// <summary>shallot.json: a burst of changes is written once, half a second after the last one.</summary>
internal sealed class ShallotService : JsonStateStore<ShallotState>, IShallotService
{
    private readonly IOfflineRecording? _recorder;

    public ShallotService(AppPaths paths, TimeProvider time, ILogger<ShallotService> logger, IUndoHistory? history = null, IOfflineRecording? recorder = null)
        : base(new StateFile<ShallotState>(paths.ShallotFile, "News", ShallotState.CurrentSchemaVersion, ShallotState.CreateDefault, Normalize), SavePolicy.Debounced(time), logger, history)
    {
        _recorder = recorder;
        if (_recorder is not null)
        {
            _recorder.Changed += OnRecorderChanged;
            AttachFinishedTake();
        }
    }

    public event EventHandler<ShallotTakeSavedEventArgs>? TakeSaved;

    public override ShallotState Update(Action<ShallotState> mutate) => Commit(ShallotChanges.Area, mutate, StoreRecording.Never);

    public ShallotState Edit(Action<ShallotState> mutate) => Commit(ShallotChanges.Area, mutate, StoreRecording.AsStep);

    private void OnRecorderChanged(object? sender, EventArgs e)
    {
        try
        {
            AttachFinishedTake();
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Could not attach a finished take to its story.");
        }
    }

    // A take belongs to its story whether or not ShallotStudio is open: once nothing is recording, a saved link
    // either gets its finished file attached, or is cleared when the file never appeared.
    private void AttachFinishedTake()
    {
        if (_recorder is not { } recorder) return;
        var status = recorder.Status;
        var state = Current;
        if (status.Active || state.RecordingRundownId is not { } id || state.RecordingFilePath is not { } path) return;

        var fileExists = File.Exists(path);
        var length = string.Equals(status.FilePath, path, StringComparison.Ordinal) ? status.Elapsed : TimeSpan.Zero;
        var slug = state.Rundown.FirstOrDefault(item => item.Id == id)?.Slug;
        var attached = false;
        Update(next =>
        {
            if (next.RecordingRundownId != id || next.RecordingFilePath != path) return;
            attached = fileExists && ShallotRecordingAssociation.TryReconcile(next, new OfflineRecordingStatus(StreamRecordingPhase.Idle, path), fileExists: true);
            if (!attached)
            {
                next.RecordingRundownId = null;
                next.RecordingFilePath = null;
            }
        });

        if (attached && slug is not null)
        {
            TakeSaved?.Invoke(this, new ShallotTakeSavedEventArgs(slug, length));
        }
    }

    protected override void CheckCanReplay(IReadOnlyList<PropertyChange> changes)
    {
        // While the recorder is busy, the rundown can't change under the take, and the story being recorded can't be edited.
        // The recorder decides, not the saved link: a link left behind by a take that ended elsewhere must never block undo.
        if (_recorder is { Status.Active: true })
        {
            var current = Current;
            var recording = current.RecordingRundownId ?? current.SelectedRundownId;
            if (changes.Any(c => c.Kind != PropertyChangeKind.Value || (recording is not null && c.Path.Contains("#" + recording))))
            {
                throw new HistoryBlockedException(HistoryWords.StopTheRecordingFirst);
            }
        }
    }

    protected override void AfterReplay(ShallotState state, IReadOnlyList<PropertyChange> changes, bool undo) =>
        ShallotChanges.SelectAfterReplay(state, changes, undo);

    protected override IReadOnlyList<PropertyChange> Diff(ShallotState before, ShallotState after) =>
        PropertyChanges.Diff(before, after, ShallotChanges.IsRecorded);

    // The words name a story and plain field names only: scripts and take paths never reach the history.
    protected override HistoryEntry CreateEntry(string area, ShallotState next, IReadOnlyList<PropertyChange> changes, string? description, string? mergeKey) =>
        new PropertyEntry(this, area, ShallotChanges.Describe(next, changes), changes) { MergeKey = ShallotChanges.MergeKeyFor(changes) };

    protected override void OnDisposing()
    {
        if (_recorder is not null) _recorder.Changed -= OnRecorderChanged;
    }

    internal static ShallotState Normalize(ShallotState state)
    {
        state ??= ShallotState.CreateDefault();
        var legacy = state.SchemaVersion < CurrentSchemaVersion;
        state.SchemaVersion = Math.Max(CurrentSchemaVersion, state.SchemaVersion);
        if (!Enum.IsDefined(state.Mode)) state.Mode = ShallotMode.Record;
        state.BroadcastName = Clean(state.BroadcastName, "Today's broadcast", 100);
        state.Graphics ??= new ShallotGraphics();
        state.Prompter ??= new ShallotPrompter();
        state.Rundown ??= [];
        state.Editions ??= [];
        state.Scripts ??= [];
        state.RundownTypes ??= [];
        if (state.Rundown.Count > 100) state.Rundown = state.Rundown.Take(100).ToList();

        NormalizeRundownTypes(state);
        EnsureRundownIds(state.Rundown);
        if (legacy)
        {
            foreach (var item in state.Rundown)
            {
                item.RundownTypeId = ShallotRundownTypes.IdFor(item.Kind);
            }
        }
        if ((legacy || state.Editions.Count == 0) && state.Scripts.Count == 0)
        {
            MigrateLegacyScripts(state);
        }
        NormalizeScripts(state);
        NormalizeRundown(state.Rundown, state);

        state.Graphics.NetworkBug = Clean(state.Graphics.NetworkBug, ShallotGraphics.DefaultNetworkBug, 40);
        state.Graphics.Slogan = Clean(state.Graphics.Slogan, "", 80);
        state.Graphics.TickerLabel = Clean(state.Graphics.TickerLabel, ShallotGraphics.DefaultTickerLabel, 40);
        state.Graphics.TickerLines = (state.Graphics.TickerLines ?? [])
            .Select(line => Clean(line, "", 240))
            .Where(static line => line.Length > 0)
            .Take(24)
            .ToList();
        state.Graphics.ApplyGlomerulusOnce();
        state.Graphics.TickerSpeed = double.IsFinite(state.Graphics.TickerSpeed)
            ? Math.Clamp(state.Graphics.TickerSpeed, 30, 320)
            : 120;
        state.Graphics.Theme = ShallotThemes.IsKnown(state.Graphics.Theme)
            ? state.Graphics.Theme
            : ShallotThemes.Default.Id;
        state.Graphics.NetworkBugTextId = CleanId(state.Graphics.NetworkBugTextId);
        state.Graphics.LowerThirdTextId = CleanId(state.Graphics.LowerThirdTextId);
        state.Graphics.TickerTextId = CleanId(state.Graphics.TickerTextId);
        state.Graphics.NetworkBugStyledWith = ShallotThemes.IsKnown(state.Graphics.NetworkBugStyledWith) ? state.Graphics.NetworkBugStyledWith : null;
        state.Graphics.LowerThirdStyledWith = ShallotThemes.IsKnown(state.Graphics.LowerThirdStyledWith) ? state.Graphics.LowerThirdStyledWith : null;
        state.Graphics.TickerStyledWith = ShallotThemes.IsKnown(state.Graphics.TickerStyledWith) ? state.Graphics.TickerStyledWith : null;

        state.Prompter.FontSize = double.IsFinite(state.Prompter.FontSize)
            ? Math.Clamp(state.Prompter.FontSize, 28, 80)
            : 46;
        state.Prompter.ScrollSpeed = double.IsFinite(state.Prompter.ScrollSpeed)
            ? Math.Clamp(state.Prompter.ScrollSpeed, 12, 160)
            : 42;
        state.TransitionName = Clean(state.TransitionName, "Fade", 200);
        state.TransitionDurationMs = Math.Clamp(state.TransitionDurationMs, 50, 20_000);

        state.SelectedRundownId = ExistingId(state.SelectedRundownId, state.Rundown);
        state.OnAirRundownId = ExistingId(state.OnAirRundownId, state.Rundown);
        state.RecordingRundownId = ExistingId(state.RecordingRundownId, state.Rundown);
        state.RecordingFilePath = state.RecordingRundownId is null
            ? null
            : CleanOptional(state.RecordingFilePath, 2000);
        if (state.RecordingFilePath is null) state.RecordingRundownId = null;
        NormalizeEditions(state);
        return state;
    }

    private const int CurrentSchemaVersion = ShallotState.CurrentSchemaVersion;

    private static void NormalizeRundownTypes(ShallotState state)
    {
        if (state.RundownTypes.Count == 0)
        {
            state.RundownTypes = ShallotRundownTypes.Defaults();
        }
        var defaults = ShallotRundownTypes.Defaults();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in state.RundownTypes)
        {
            if (string.IsNullOrWhiteSpace(type.Id) || !seen.Add(type.Id))
            {
                do type.Id = StudioIds.New();
                while (!seen.Add(type.Id));
            }

            var builtIn = defaults.FirstOrDefault(item => item.Id == type.Id);
            type.BuiltIn = builtIn is not null;
            type.Name = Clean(type.Name, "Rundown type", 60);
            if (builtIn is not null) type.Name = builtIn.Name;
        }

        foreach (var missing in defaults.Where(item => !seen.Contains(item.Id)))
        {
            state.RundownTypes.Add(missing);
            seen.Add(missing.Id);
        }

        if (state.RundownTypes.Count > 32)
        {
            var customRoom = 32 - defaults.Count;
            state.RundownTypes = state.RundownTypes
                .Where(type => defaults.Any(item => item.Id == type.Id))
                .Concat(state.RundownTypes.Where(type => defaults.All(item => item.Id != type.Id)).Take(customRoom))
                .ToList();
        }

        state.RundownTypes.Sort((left, right) =>
        {
            var leftIndex = defaults.FindIndex(item => item.Id == left.Id);
            var rightIndex = defaults.FindIndex(item => item.Id == right.Id);
            if (leftIndex < 0 && rightIndex < 0) return 0;
            if (leftIndex < 0) return 1;
            if (rightIndex < 0) return -1;
            return leftIndex.CompareTo(rightIndex);
        });
    }

    private static void MigrateLegacyScripts(ShallotState state)
    {
        foreach (var item in state.Rundown.Where(item => !string.IsNullOrWhiteSpace(item.Script)))
        {
            var script = new ShallotScript
            {
                Name = Clean(item.Slug, "Untitled script", 100),
                LastTouchedAt = DateTimeOffset.MinValue.AddSeconds(state.Scripts.Count),
                Sections =
                [
                    new ShallotScriptSection
                    {
                        RundownTypeId = ShallotRundownTypes.IdFor(item.Kind),
                        Text = item.Script,
                    },
                ],
            };
            item.ScriptId = script.Id;
            state.Scripts.Add(script);
        }
    }

    private static void NormalizeScripts(ShallotState state)
    {
        if (state.Scripts.Count > 100)
        {
            state.Scripts = state.Scripts
                .OrderByDescending(script => script.LastTouchedAt)
                .Take(100)
                .ToList();
        }

        EnsureIds(state.Scripts);
        foreach (var script in state.Scripts)
        {
            script.Name = Clean(script.Name, "Untitled script", 100);
            script.Sections ??= [];
            if (script.Sections.Count == 0)
            {
                script.Sections.Add(new ShallotScriptSection());
            }
            if (script.Sections.Count > 40)
            {
                script.Sections = script.Sections.Take(40).ToList();
            }

            EnsureIds(script.Sections);
            foreach (var section in script.Sections)
            {
                section.RundownTypeId = state.FindRundownType(section.RundownTypeId)?.Id
                    ?? ShallotRundownTypes.ReportId;
                section.Text ??= "";
                if (section.Text.Length > 200_000) section.Text = section.Text[..200_000];
            }
        }

        state.SelectedScriptId = state.Scripts.Any(script => script.Id == state.SelectedScriptId)
            ? state.SelectedScriptId
            : ShallotScriptEdits.MostRecent(state.Scripts)?.Id;
    }

    private static void NormalizeRundown(List<ShallotRundownItem> rundown, ShallotState state)
    {
        if (rundown.Count > 100) rundown.RemoveRange(100, rundown.Count - 100);
        EnsureRundownIds(rundown);
        foreach (var item in rundown)
        {
            if (!Enum.IsDefined(item.Kind)) item.Kind = ShallotSegmentKind.Report;
            item.RundownTypeId = state.FindRundownType(item.RundownTypeId)?.Id
                ?? ShallotRundownTypes.IdFor(item.Kind);
            if (state.FindRundownType(item.RundownTypeId) is { BuiltIn: true })
            {
                item.Kind = ShallotRundownTypes.KindFor(item.RundownTypeId);
            }
            item.Slug = Clean(item.Slug, "New story", 80);
            item.Headline = Clean(item.Headline, "Your headline", 180);
            item.Presenter = Clean(item.Presenter, "Anchor", 100);
            item.Role = Clean(item.Role, "Studio desk", 120);
            item.Location = CleanOptional(item.Location, 120);
            item.SceneName = CleanOptional(item.SceneName, 300);
            item.Script ??= "";
            if (item.Script.Length > 200_000) item.Script = item.Script[..200_000];
            item.ScriptId = CleanId(item.ScriptId);
            if (item.ScriptId is not null && state.Scripts.All(script => script.Id != item.ScriptId))
            {
                item.ScriptId = null;
                item.Script = "";
            }
            item.RecordingPath = CleanOptional(item.RecordingPath, 2000);
            item.DurationSeconds = Math.Clamp(item.DurationSeconds <= 0 ? 60 : item.DurationSeconds, 5, 3600);
        }
    }

    private static void NormalizeEditions(ShallotState state)
    {
        if (state.Editions.Count > 20)
        {
            var activeBeforeCap = state.Editions.FirstOrDefault(edition => edition.Id == state.ActiveEditionId);
            var kept = state.Editions.Take(20).ToList();
            if (activeBeforeCap is not null && kept.All(edition => edition.Id != activeBeforeCap.Id))
            {
                kept = [.. kept.Take(19), activeBeforeCap];
            }
            state.Editions = kept;
        }
        EnsureIds(state.Editions);
        foreach (var edition in state.Editions)
        {
            edition.Name = Clean(edition.Name, "Untitled edition", 100);
            edition.Rundown ??= [];
            NormalizeRundown(edition.Rundown, state);
            edition.SelectedRundownId = ExistingId(edition.SelectedRundownId, edition.Rundown);
        }

        if (state.Editions.Count == 0)
        {
            var edition = new ShallotEdition
            {
                Name = state.BroadcastName,
                Rundown = state.Rundown,
                SelectedRundownId = state.SelectedRundownId,
            };
            state.Editions.Add(edition);
            state.ActiveEditionId = edition.Id;
        }

        var active = state.Editions.FirstOrDefault(edition => edition.Id == state.ActiveEditionId)
            ?? state.Editions[0];
        state.ActiveEditionId = active.Id;
        active.Name = state.BroadcastName;
        active.Rundown = StudioJson.DeepClone(state.Rundown);
        active.SelectedRundownId = state.SelectedRundownId;
    }

    private static void EnsureRundownIds(IEnumerable<ShallotRundownItem> items)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.Id) && seen.Add(item.Id)) continue;
            do
            {
                item.Id = StudioIds.New();
            }
            while (!seen.Add(item.Id));
        }
    }

    private static void EnsureIds<T>(IEnumerable<T> items) where T : class
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var id = GetId(item);
            if (!string.IsNullOrWhiteSpace(id) && seen.Add(id)) continue;
            do
            {
                id = StudioIds.New();
                SetId(item, id);
            }
            while (!seen.Add(id));
        }

        static string? GetId(T item) => item switch
        {
            ShallotEdition edition => edition.Id,
            ShallotScript script => script.Id,
            ShallotScriptSection section => section.Id,
            ShallotRundownType type => type.Id,
            _ => null,
        };

        static void SetId(T item, string id)
        {
            switch (item)
            {
                case ShallotEdition edition: edition.Id = id; break;
                case ShallotScript script: script.Id = id; break;
                case ShallotScriptSection section: section.Id = id; break;
                case ShallotRundownType type: type.Id = id; break;
            }
        }
    }

    private static string? ExistingId(string? id, IReadOnlyCollection<ShallotRundownItem> items) =>
        id is not null && items.Any(item => item.Id == id) ? id : null;

    private static string Clean(string? value, string fallback, int maxLength)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0) text = fallback;
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    private static string? CleanOptional(string? value, int maxLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    private static string? CleanId(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

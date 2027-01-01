using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using StreamStudio.App.Components.Pages;
using StreamStudio.App.Components.Shared;
using StreamStudio.Core.Alerts;
using StreamStudio.Core.Platforms;
using StreamStudio.Core.Platforms.Twitch;
using StreamStudio.Core.Presentation.Tools;
using StreamStudio.Core.Relay;
using StreamStudio.Core.Storage;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Storage;
using SoundboardModel = StreamStudio.Core.Studio.Soundboard;

namespace StreamStudio.IntegrationTests.Components;

#pragma warning disable BL0006 // The rendered Razor bindings are inspected without starting a browser.

public sealed class SoundSelectionTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly string Media = MediaIds.New(".wav");
    private static readonly string Imported = MediaIds.New(".mp3");

    [Fact]
    public async Task Tag_filter_marks_partial_groups_and_updates_after_group_toggle_and_parameter_changes()
    {
        var studio = new InMemoryStudio(new StudioState
        {
            SoundTagGroups = [new SoundTagGroup { Id = "mood", Name = "Mood" }],
        });
        var sounds = new[]
        {
            new SoundItem { Tags = [new SoundTag { GroupId = "mood", Name = "Funny" }, new SoundTag { GroupId = "mood", Name = "Loud" }] },
        };
        var filter = new SoundTagFilter { Sounds = sounds, SelectedKeys = [SoundTags.Key("mood", "Funny")] };
        Inject(filter, "Studio", studio);
        Call(filter, "OnParametersSet");

        Assert.Equal(("false", "true"), GroupCheckbox(filter));
        var group = SoundTags.Choices(studio.Current, sounds).Single();
        await (Task)Call(filter, "ToggleGroupAsync", group)!;
        Assert.Equal(("true", "false"), GroupCheckbox(filter));

        filter.SelectedKeys = [];
        Call(filter, "OnParametersSet");
        Assert.Equal(("false", "false"), GroupCheckbox(filter));

        filter.SelectedKeys = [SoundTags.Key("mood", "Loud")];
        Call(filter, "OnParametersSet");
        Assert.Equal(("false", "true"), GroupCheckbox(filter));

        filter.SelectedKeys = [SoundTags.Key("mood", "Removed")];
        Call(filter, "OnParametersSet");
        Assert.Empty((IReadOnlyCollection<string>)FieldValue(filter, "_selected"));
        Assert.Equal([], (IReadOnlyCollection<string>?)FieldValue(filter, "_pendingSelection"));
    }

    [Fact]
    public async Task Reward_editor_watches_studio_and_prunes_a_stale_tag_selection()
    {
        var mood = new SoundTagGroup { Id = "mood", Name = "Mood" };
        var first = new SoundItem
        {
            Id = "first",
            Name = "First",
            MediaId = Media,
            Tags = [new SoundTag { GroupId = "mood", Name = "Funny" }],
        };
        var second = new SoundItem
        {
            Id = "second",
            Name = "Second",
            MediaId = Media,
            Tags = [new SoundTag { GroupId = "mood", Name = "Loud" }],
        };
        var studio = new InMemoryStudio(new StudioState
        {
            SoundTagGroups = [mood],
            Soundboards = [new SoundboardModel { Sounds = [first, second] }],
            Goals = [new Goal { Id = "goal", CelebrationSoundMediaId = Media }],
            Timers = [new StreamTimer { Id = "timer", EndSoundMediaId = Media }],
            Alerts = new AlertSettings { Rules = [.. AlertCatalog.All.Select(i => AlertCatalog.NewRule(i.Kind))] },
        });
        var page = new SoundRewards();
        Inject(page, "Studio", studio);
        Inject(page, "Rewards", new FakeRewards());
        Inject(page, "Account", Stub<ITwitchAccount>(
            ("Status", new TwitchAccountStatus(ChannelConnection.Connected, "viewer")),
            ("Scopes", new HashSet<string> { TwitchScopes.ManageRedemptions, TwitchScopes.Redemptions })));
        Inject(page, "Listening", Stub<ITwitchAlerts>());
        Inject(page, "Overlay", Stub<IOverlayInfo>(("ObsClientCount", 1)));
        Inject(page, "Media", Stub<IMediaLibrary>());

        await (Task)typeof(SoundRewards).GetMethod("OnInitializedAsync", Private)!.Invoke(page, [])!;
        Assert.True(studio.HasListeners);
        studio.Current.Alerts.SoundRewardsEnabled = true;
        Field(page, "_editing", true);
        Call(page, "SetSoundTagFilter", (IReadOnlyCollection<string>)new[] { SoundTags.Key("mood", "Funny") });

        var before = Select(page);
        Assert.Equal(["", "first"], before.Options.Select(o => o.Value));

        studio.Current.Soundboards[0].Sounds.RemoveAll(sound => sound.Id == "first");
        studio.Current.SoundTagGroups.Clear();

        var after = Select(page);
        Assert.Equal(["", "second"], after.Options.Select(o => o.Value));

        var filter = new SoundTagFilter
        {
            Sounds = studio.Current.Soundboards.SelectMany(board => board.Sounds).ToArray(),
            SelectedKeys = [SoundTags.Key("mood", "Funny")],
        };
        Inject(filter, "Studio", studio);
        Call(filter, "OnParametersSet");
        Assert.Empty((IReadOnlyCollection<string>)FieldValue(filter, "_selected"));
        Assert.Equal([], (IReadOnlyCollection<string>?)FieldValue(filter, "_pendingSelection"));
    }

    [Fact]
    public void Options_keep_button_ids_and_restore_linked_or_media_only_choices()
    {
        var sounds = Sounds();
        Assert.Equal("second", SoundSelection.Value("second", Media));
        Assert.True(SoundSelection.HasOption(sounds, "second"));
        Assert.False(SoundSelection.HasOption(sounds, Media));
        Assert.Equal(Media, SoundSelection.Value(null, Media));
        Assert.Equal("removed", SoundSelection.Value("removed", Media));
        Assert.Null(SoundSelection.Value(null, null));

        var trim = new SoundTrim { StartSeconds = 8 };
        var choice = SoundSelection.Pick(sounds, Media, null, Media, trim, "Imported name");
        Assert.Equal(new SoundChoice(Media, null, trim, "Imported name"), choice);
        choice = SoundSelection.Pick(sounds, "removed", "removed", Media, trim, "Removed button");
        Assert.Equal(new SoundChoice(Media, "removed", trim, "Removed button"), choice);
        Assert.Null(SoundSelection.Preview(sounds, "removed", Media));
        Assert.Same(sounds[0], SoundSelection.Preview(sounds, null, Media));
        Assert.Same(sounds[1], SoundSelection.Preview(sounds, "second", Media));
    }

    [Fact]
    public async Task Goals_and_timers_select_and_restore_the_exact_duplicate()
    {
        var studio = Studio();
        var goal = new Goals();
        Inject(goal, "Studio", studio);
        Field(goal, "_goals", new StageItemList<Goal>(studio, StudioItemKinds.Goals));
        var timer = new Timers();
        Inject(timer, "Studio", studio);
        Inject(timer, "Relay", Stub<IRelayEngine>(("Status", RelayStatus.Initial)));
        Field(timer, "_timers", new StageItemList<StreamTimer>(studio, StudioItemKinds.Timers));

        foreach (var page in new ComponentBase[] { goal, timer })
        {
            var select = Select(page);
            Assert.Equal(Media, select.Value);
            Assert.True(select.Options.Select(o => o.Value).SequenceEqual(["", Media, "first", "second"]), $"{page.GetType().Name}: {string.Join(" | ", select.Options.Select(o => $"{o.Value}:{o.Label}"))}");
            await select.Change("second");
            Assert.Equal("second", Select(page).Value);
            Assert.Equal(["", "first", "second"], Select(page).Options.Select(o => o.Value));
        }

        Assert.Equal("second", studio.Current.Goals[0].CelebrationSoundId);
        Assert.Equal(Media, studio.Current.Goals[0].CelebrationSoundMediaId);
        Assert.Equal(4, studio.Current.Goals[0].CelebrationSoundTrim!.StartSeconds);
        Assert.Equal("second", studio.Current.Timers[0].EndSoundId);
        Assert.Equal(Media, studio.Current.Timers[0].EndSoundMediaId);
        Assert.Equal(4, studio.Current.Timers[0].EndSoundTrim!.StartSeconds);

        var events = new Events();
        Inject(timer, "StudioEvents", events);
        Call(timer, "TestEndSound", "second", Media);
        Assert.Equal("second", Assert.Single(events.Previews));

        await Select(goal).Change("first");
        await Select(timer).Change("first");
        Assert.Null(studio.Current.Goals[0].CelebrationSoundTrim);
        Assert.Null(studio.Current.Timers[0].EndSoundTrim);
        await Select(goal).Change("");
        await Select(timer).Change("");
        Assert.Null(studio.Current.Goals[0].CelebrationSoundId);
        Assert.Null(studio.Current.Timers[0].EndSoundId);
        await Select(goal).Change(Imported);
        await Select(timer).Change(Imported);
        Assert.Equal(Imported, Select(goal).Value);
        Assert.Equal(Imported, Select(timer).Value);
        Assert.Null(studio.Current.Goals[0].CelebrationSoundId);
        Assert.Null(studio.Current.Timers[0].EndSoundId);
    }

    [Fact]
    public async Task Alerts_restore_the_linked_button_and_keep_imported_media_and_name()
    {
        var studio = Studio();
        studio.Current.Alerts.Rules[0].SoundId = "second";
        studio.Current.Alerts.Rules[0].SoundName = "Second";
        studio.Current.Alerts.Rules[0].SoundTrim = new SoundTrim { StartSeconds = 4 };
        var page = new Alerts();
        Inject(page, "Studio", studio);
        Inject(page, "Listening", Stub<ITwitchAlerts>(("Status", AlertsStatus.Off)));
        Inject(page, "Queue", Stub<IAlertQueue>(("Status", AlertQueueStatus.Idle), ("Recent", Array.Empty<AlertHistoryItem>())));

        var select = Select(page);
        Assert.Equal("second", select.Value);
        Assert.Equal(["", "first", "second"], select.Options.Select(o => o.Value));
        await select.Change("first");
        var rule = studio.Current.Alerts.Rules[0];
        Assert.Equal("first", rule.SoundId);
        Assert.Equal("First", rule.SoundName);
        Assert.Null(rule.SoundTrim);

        await Select(page).Change("second");
        rule = studio.Current.Alerts.Rules[0];
        Assert.Equal("second", rule.SoundId);
        Assert.Equal("Second", rule.SoundName);
        Assert.Equal(4, rule.SoundTrim!.StartSeconds);

        await Select(page).Change("");
        Assert.Null(studio.Current.Alerts.Rules[0].SoundName);
        await Select(page).Change(Imported);
        rule = studio.Current.Alerts.Rules[0];
        Assert.Equal(Imported, rule.SoundMediaId);
        Assert.Null(rule.SoundId);
        Assert.Null(rule.SoundTrim);
        rule.SoundName = "Imported name";
        rule.SoundTrim = new SoundTrim { StartSeconds = 7 };
        var imported = Select(page);
        Assert.Equal(Imported, imported.Value);
        Assert.True(imported.Options.Any(o => o.Value == Imported && o.Label == "Imported name"), string.Join(" | ", imported.Options.Select(o => $"{o.Value}:{o.Label}")));
        await imported.Change(Imported);
        Assert.Equal("Imported name", studio.Current.Alerts.Rules[0].SoundName);
        Assert.Equal(7, studio.Current.Alerts.Rules[0].SoundTrim!.StartSeconds);

        rule = studio.Current.Alerts.Rules[0];
        rule.SoundId = "removed";
        rule.SoundName = "Removed button";
        var removed = Select(page);
        Assert.Equal("removed", removed.Value);
        Assert.Contains(removed.Options, o => o.Value == "removed" && o.Label == "Removed button");
        await removed.Change("removed");
        Assert.Equal("removed", studio.Current.Alerts.Rules[0].SoundId);
        Assert.Equal(7, studio.Current.Alerts.Rules[0].SoundTrim!.StartSeconds);
    }

    [Fact]
    public async Task Rewards_restore_by_id_and_save_the_matching_name_even_when_another_button_is_first()
    {
        var studio = Studio();
        studio.Current.Alerts.SoundRewardsEnabled = true;
        var rewards = new FakeRewards();
        var page = new SoundRewards();
        Inject(page, "Studio", studio);
        Inject(page, "Rewards", rewards);
        Inject(page, "Account", Stub<ITwitchAccount>(
            ("Status", new TwitchAccountStatus(ChannelConnection.Connected, "viewer")),
            ("Scopes", new HashSet<string> { TwitchScopes.ManageRedemptions, TwitchScopes.Redemptions })));
        Inject(page, "Listening", Stub<ITwitchAlerts>());
        Inject(page, "Overlay", Stub<IOverlayInfo>(("ObsClientCount", 1)));
        Inject(page, "Media", Stub<IMediaLibrary>());

        var reward = new SoundRewardView("reward", "Reward", 100, null, true, false, Media, "Saved name", 0.8, false, false)
        {
            SoundId = "second", SoundTrim = new SoundTrim { StartSeconds = 4 },
        };
        Call(page, "Edit", reward);
        var select = Select(page);
        Assert.Equal("second", select.Value);
        Assert.Equal(["", "first", "second"], select.Options.Select(o => o.Value));
        await (Task)Call(page, "Save")!;
        Assert.Equal(("reward", Media, "second", "Second", 4), rewards.Saved);

        Call(page, "Edit", reward with { SoundName = "Saved name", SoundId = null, SoundTrim = new SoundTrim { StartSeconds = 7 } });
        select = Select(page);
        Assert.Equal(Media, select.Value);
        Assert.True(select.Options.Any(o => o.Value == Media && o.Label == "Saved name"), string.Join(" | ", select.Options.Select(o => $"{o.Value}:{o.Label}")));
        await select.Change(Media);
        await (Task)Call(page, "Save")!;
        Assert.Equal(("reward", Media, null, "Saved name", 7), rewards.Saved);

        Call(page, "Edit", reward with { SoundId = "removed", SoundName = "Removed button", SoundTrim = new SoundTrim { StartSeconds = 6 } });
        select = Select(page);
        Assert.Equal("removed", select.Value);
        await (Task)Call(page, "Save")!;
        Assert.Equal(("reward", Media, "removed", "Removed button", 6), rewards.Saved);

        Call(page, "Edit", reward);
        await Select(page).Change("first");
        await (Task)Call(page, "Save")!;
        Assert.Equal(("reward", Media, "first", "First", null), rewards.Saved);
        Call(page, "NewReward");
        await Select(page).Change("second");
        await (Task)Call(page, "Save")!;
        Assert.Equal((null, Media, "second", "Second", 4), rewards.Saved);
    }

    private static SoundItem[] Sounds() =>
    [
        new() { Id = "first", Name = "First", MediaId = Media },
        new() { Id = "second", Name = "Second", MediaId = Media, Trim = new SoundTrim { StartSeconds = 4 } },
    ];

    private static InMemoryStudio Studio()
    {
        var state = new StudioState
        {
            Soundboards = [new SoundboardModel { Sounds = [.. Sounds()] }],
            Goals = [new Goal { Id = "goal", CelebrationSoundMediaId = Media }],
            Timers = [new StreamTimer { Id = "timer", EndSoundMediaId = Media }],
            Alerts = new AlertSettings { Rules = [.. AlertCatalog.All.Select(i => AlertCatalog.NewRule(i.Kind))] },
        };
        state.Alerts.Rules[0].SoundMediaId = Media;
        return new InMemoryStudio(state);
    }

    private sealed record Option(string? Value, string Label);
    private sealed record SelectView(string? Value, Option[] Options, Func<string, Task> Change);

    private static (string Checked, string Indeterminate) GroupCheckbox(ComponentBase component)
    {
        using var builder = new RenderTreeBuilder();
        typeof(ComponentBase).GetMethod("BuildRenderTree", Private)!.Invoke(component, [builder]);
        var frames = builder.GetFrames();
        for (var i = 0; i < frames.Count; i++)
        {
            var frame = frames.Array[i];
            if (frame.FrameType != RenderTreeFrameType.Element || frame.ElementName != "input") continue;
            var attributes = new Dictionary<string, object?>();
            for (var j = i + 1; j < frames.Count && frames.Array[j].FrameType == RenderTreeFrameType.Attribute; j++)
                attributes[frames.Array[j].AttributeName] = frames.Array[j].AttributeValue;
            if (!attributes.TryGetValue("data-indeterminate", out var mixed)) continue;
            Assert.False(attributes.ContainsKey("aria-checked"));
            return (attributes.GetValueOrDefault("checked") is true ? "true" : "false", Assert.IsType<string>(mixed));
        }
        throw new InvalidOperationException("No group checkbox was rendered.");
    }

    private static SelectView Select(ComponentBase component)
    {
        using var builder = new RenderTreeBuilder();
        typeof(ComponentBase).GetMethod("BuildRenderTree", Private)!.Invoke(component, [builder]);
        var frames = builder.GetFrames();
        for (var i = 0; i < frames.Count; i++)
        {
            var frame = frames.Array[i];
            if (frame.FrameType != RenderTreeFrameType.Element || frame.ElementName != "select") continue;
            string? value = null;
            Func<string, Task>? change = null;
            var options = new List<Option>();
            var j = i + 1;
            for (; j < i + frame.ElementSubtreeLength && frames.Array[j].FrameType == RenderTreeFrameType.Attribute; j++)
            {
                var child = frames.Array[j];
                if (child.AttributeName == "value") value = child.AttributeValue as string;
                if (child.AttributeName == "onchange")
                {
                    var callback = child.AttributeValue as MulticastDelegate;
                    if (child.AttributeValue is EventCallback eventCallback)
                        callback = (MulticastDelegate?)typeof(EventCallback).GetField("Delegate", Private)!.GetValue(eventCallback);
                    Assert.NotNull(callback);
                    change = v => callback.DynamicInvoke(new ChangeEventArgs { Value = v }) as Task ?? Task.CompletedTask;
                }
            }
            for (; j < i + frame.ElementSubtreeLength; j++)
            {
                var child = frames.Array[j];
                if (child.FrameType != RenderTreeFrameType.Element || child.ElementName != "option") continue;
                var optionValue = "";
                var label = "";
                for (var k = j + 1; k < j + child.ElementSubtreeLength; k++)
                {
                    var part = frames.Array[k];
                    if (part.FrameType == RenderTreeFrameType.Attribute && part.AttributeName == "value") optionValue = part.AttributeValue as string ?? "";
                    if (part.FrameType == RenderTreeFrameType.Text) label += part.TextContent;
                    if (part.FrameType == RenderTreeFrameType.Markup) label += part.MarkupContent;
                }
                options.Add(new Option(optionValue, label));
            }
            Assert.NotNull(change);
            return new SelectView(value, [.. options], change);
        }
        throw new InvalidOperationException("No sound select was rendered.");
    }

    private static void Inject(object target, string property, object value) => target.GetType().GetProperty(property, Private)!.SetValue(target, value);
    private static void Field(object target, string name, object value) => target.GetType().GetField(name, Private)!.SetValue(target, value);
    private static object? FieldValue(object target, string name) => target.GetType().GetField(name, Private)!.GetValue(target);
    private static object? Call(object target, string method, params object?[] args) => target.GetType().GetMethod(method, Private)!.Invoke(target, args);

    public class Proxy : DispatchProxy
    {
        public Dictionary<string, object?> Values { get; } = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method?.Name.StartsWith("get_", StringComparison.Ordinal) == true ? Values.GetValueOrDefault(method.Name[4..]) : null;
    }

    private static T Stub<T>(params (string Name, object? Value)[] values) where T : class
    {
        var proxy = DispatchProxy.Create<T, Proxy>();
        var stub = (Proxy)(object)proxy;
        foreach (var (name, value) in values) stub.Values[name] = value;
        return proxy;
    }

    private sealed class Events : IStudioEvents
    {
        public List<string> Previews { get; } = [];
        public void PreviewSound(string soundId) => Previews.Add(soundId);
        public void PlaySound(string soundId) { }
        public void StopAllSounds() { }
        public void Celebrate(string goalId) { }
    }

    private sealed class FakeRewards : ITwitchSoundRewards
    {
        public (string? Id, string Media, string? SoundId, string? Name, double? Trim)? Saved { get; private set; }
        public IReadOnlyList<SoundRewardView> Rewards => [];
        public Task<SoundRewardResult> RefreshAsync(CancellationToken cancellationToken = default) => Task.FromResult(SoundRewardResult.Ok);
        public Task<bool?> TitleTakenByOtherAsync(string title, CancellationToken cancellationToken = default) => Task.FromResult<bool?>(false);
        public Task<SoundRewardResult> AdoptUnmappedAsync(string? rewardId, string title, string soundMediaId, string? soundName, double volume, CancellationToken cancellationToken = default) => Task.FromResult(SoundRewardResult.Ok);
        public Task<SoundRewardResult> CreateAsync(string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, CancellationToken cancellationToken = default) => Task.FromResult(SoundRewardResult.Ok);
        public Task<SoundRewardResult> UpdateAsync(string id, string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, CancellationToken cancellationToken = default) => Task.FromResult(SoundRewardResult.Ok);
        public Task<SoundRewardResult> CreateAsync(string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, string? soundId, SoundTrim? trim, CancellationToken cancellationToken = default)
        {
            Saved = (null, soundMediaId, soundId, soundName, trim?.StartSeconds);
            return Task.FromResult(SoundRewardResult.Ok);
        }
        public Task<SoundRewardResult> UpdateAsync(string id, string name, int cost, int? cooldownSeconds, string soundMediaId, string? soundName, double volume, string? soundId, SoundTrim? trim, CancellationToken cancellationToken = default)
        {
            Saved = (id, soundMediaId, soundId, soundName, trim?.StartSeconds);
            return Task.FromResult(SoundRewardResult.Ok);
        }
        public Task<SoundRewardResult> PauseAsync(string id, bool paused, CancellationToken cancellationToken = default) => Task.FromResult(SoundRewardResult.Ok);
        public Task<SoundRewardResult> DeleteAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult(SoundRewardResult.Ok);
    }
}

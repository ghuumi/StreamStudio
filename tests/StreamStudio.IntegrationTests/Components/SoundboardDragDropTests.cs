using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StreamStudio.Core.Presentation.Changes;
using StreamStudio.Core.Presentation.Tools;
using StreamStudio.Core.Studio;
using StreamStudio.Core.Tests.Storage;
using SoundboardModel = StreamStudio.Core.Studio.Soundboard;
using SoundboardPage = StreamStudio.App.Components.Pages.Soundboard;

namespace StreamStudio.IntegrationTests.Components;

#pragma warning disable BL0006 // These tests inspect the Razor event bindings without starting a browser.

public sealed class SoundboardDragDropTests
{
    [Fact]
    public async Task A_group_dropped_on_an_occupied_groups_sound_nests_in_that_group()
    {
        var page = new Page(
            [new() { Id = "moving" }, new() { Id = "target" }],
            [new() { Id = "sound", GroupId = "target" }]);

        await page.FireGroupAsync("moving", "ondragstart");
        await page.FireSoundAsync("sound", "ondrop");

        Assert.Equal("target", page.Group("moving").ParentId);
        Assert.Equal("target", page.Sound("sound").GroupId);
        Assert.Equal(HistoryWords.MovedGroup, Assert.Single(page.Studio.Descriptions));
        await page.FireSoundAsync("sound", "ondrop");
        Assert.Equal(1, page.Studio.Updates);
    }

    [Theory]
    [InlineData("target")]
    [InlineData(null)]
    public async Task A_sound_dropped_on_another_sound_reorders_before_it(string? groupId)
    {
        var page = new Page(
            [new() { Id = "target" }],
            [new() { Id = "first", GroupId = groupId }, new() { Id = "second", GroupId = groupId }, new() { Id = "third", GroupId = groupId }]);

        await page.FireSoundAsync("third", "ondragstart");
        await page.FireSoundAsync("second", "ondrop");

        Assert.Equal(["first", "third", "second"], page.Board.Sounds.Select(s => s.Id));
        Assert.All(page.Board.Sounds, sound => Assert.Equal(groupId, sound.GroupId));
        Assert.Equal(HistoryWords.ReorderedSound, Assert.Single(page.Studio.Descriptions));
    }

    [Fact]
    public async Task A_sound_dropped_on_another_groups_sound_moves_before_it()
    {
        var page = new Page(
            [new() { Id = "source" }, new() { Id = "target" }],
            [new() { Id = "moving", GroupId = "source" }, new() { Id = "first", GroupId = "target" }, new() { Id = "second", GroupId = "target" }]);

        await page.FireSoundAsync("moving", "ondragstart");
        await page.FireSoundAsync("second", "ondrop");

        Assert.Equal("target", page.Sound("moving").GroupId);
        Assert.Equal(["first", "moving", "second"], page.Board.Sounds.Where(s => s.GroupId == "target").Select(s => s.Id));
        Assert.Equal(HistoryWords.MovedSoundToAnotherGroup, Assert.Single(page.Studio.Descriptions));
    }

    [Fact]
    public async Task A_group_dropped_on_a_group_header_still_reorders_before_it()
    {
        var page = new Page([new() { Id = "first" }, new() { Id = "second" }, new() { Id = "third" }], []);

        await page.FireGroupAsync("third", "ondragstart");
        await page.FireGroupAsync("first", "ondrop");

        Assert.Equal(["third", "first", "second"], page.Board.Groups.Select(g => g.Id));
        Assert.Equal(HistoryWords.MovedGroup, Assert.Single(page.Studio.Descriptions));
    }

    [Fact]
    public async Task A_group_dropped_on_an_unassigned_sound_moves_to_the_end_of_the_root()
    {
        var page = new Page(
            [new() { Id = "target" }, new() { Id = "moving", ParentId = "target" }, new() { Id = "other" }],
            [new() { Id = "sound" }]);

        await page.FireGroupAsync("moving", "ondragstart");
        await page.FireSoundAsync("sound", "ondrop");

        Assert.Null(page.Group("moving").ParentId);
        Assert.Equal(["target", "other", "moving"], page.Board.Groups.Select(g => g.Id));
        Assert.Equal(HistoryWords.MovedGroup, Assert.Single(page.Studio.Descriptions));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_pointer_drop_redraws_after_opening_the_destination(bool group)
    {
        var studio = new InMemoryStudio(new StudioState
        {
            Soundboards = [new SoundboardModel
            {
                Id = "board",
                Groups = [new SoundGroup { Id = "target" }, new SoundGroup { Id = "moving" }],
                Sounds = [new SoundItem { Id = "sound" }],
            }],
        });
        var component = new RenderedSoundboard(studio);
        typeof(SoundboardPage).GetProperty("Studio", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(component, studio);
        using var services = new ServiceCollection().BuildServiceProvider();
        await using var renderer = new TestRenderer(services);

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.ShowAsync(component);
            Assert.False(component.DestinationWasOpen);
            var moved = group
                ? component.DropGroupFromJs("board", "moving", "target", null)
                : component.DropSoundFromJs("board", "sound", "target", null);
            Assert.True(moved);
            Assert.True(component.DestinationWasOpen);
        });
    }

    private sealed class RenderedSoundboard(InMemoryStudio studio) : SoundboardPage
    {
        public bool DestinationWasOpen { get; private set; }

        protected override void OnInitialized() => Watch(studio);

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var openGroups = (HashSet<string>)typeof(SoundboardPage)
                .GetField("_openGroups", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(this)!;
            DestinationWasOpen = openGroups.Contains("target");
            builder.AddContent(0, DestinationWasOpen);
        }
    }

    private sealed class TestRenderer(IServiceProvider services) : Renderer(services, NullLoggerFactory.Instance)
    {
        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public Task ShowAsync(IComponent component) => RenderRootComponentAsync(AssignRootComponentId(component));

        protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;

        protected override void HandleException(Exception exception) => throw exception;
    }

    private sealed class Page
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string BoardId = "board";
        private readonly SoundboardPage _component = new();

        public Page(List<SoundGroup> groups, List<SoundItem> sounds)
        {
            Studio = new InMemoryStudio(new StudioState { Soundboards = [new SoundboardModel { Id = BoardId, Groups = groups, Sounds = sounds }] });
            typeof(SoundboardPage).GetProperty("Studio", PrivateInstance)!.SetValue(_component, Studio);
            typeof(SoundboardPage).GetField("_sounds", PrivateInstance)!.SetValue(_component, new StudioItemList<SoundItem>(Studio, StudioItemKinds.Sounds));
        }

        public InMemoryStudio Studio { get; }
        public SoundboardModel Board => Studio.Current.Soundboards.Single();
        public SoundGroup Group(string id) => Board.Groups.Single(g => g.Id == id);
        public SoundItem Sound(string id) => Board.Sounds.Single(s => s.Id == id);

        public Task FireSoundAsync(string id, string eventName)
        {
            var sound = Sound(id);
            var fragment = (RenderFragment)typeof(SoundboardPage).GetMethod("SoundTiles", PrivateInstance)!.Invoke(_component,
                [BoardId, Board.Sounds.Where(s => s.GroupId == sound.GroupId), Board.Groups.FirstOrDefault(g => g.Id == sound.GroupId)?.Color, sound.GroupId])!;
            return FireAsync(fragment, id, "div", eventName);
        }

        public Task FireGroupAsync(string id, string eventName)
        {
            var fragment = (RenderFragment)typeof(SoundboardPage).GetMethod("GroupList", PrivateInstance)!.Invoke(_component, [Board, null, Board.Sounds, null])!;
            return FireAsync(fragment, id, "summary", eventName);
        }

        // Render just the Razor fragment so the real event binding is tested without needing the shell or a browser.
        private static Task FireAsync(RenderFragment fragment, string id, string element, string eventName)
        {
            using var builder = new RenderTreeBuilder();
            fragment(builder);
            var frames = builder.GetFrames();
            for (var i = 0; i < frames.Count; i++)
            {
                var frame = frames.Array[i];
                if (frame.FrameType != RenderTreeFrameType.Element || frame.ElementName != element && (element != "summary" || frame.ElementName != "section")) continue;
                if (frame.ElementName == "section")
                {
                    if (!HasItem(frames, i, id)) continue;
                    for (var child = i + 1; child < i + frame.ElementSubtreeLength; child++)
                        if (frames.Array[child].FrameType == RenderTreeFrameType.Element && frames.Array[child].ElementName == element)
                            return FireElementAsync(frames, child, eventName);
                }
                else if (HasItem(frames, i, id))
                {
                    return FireElementAsync(frames, i, eventName);
                }
            }

            throw new InvalidOperationException($"No {element} for {id}.");
        }

        private static bool HasItem(ArrayRange<RenderTreeFrame> frames, int element, string id)
        {
            for (var i = element + 1; i < frames.Count && frames.Array[i].FrameType == RenderTreeFrameType.Attribute; i++)
                if (frames.Array[i].AttributeName == "data-item-id" && Equals(frames.Array[i].AttributeValue, id)) return true;
            return false;
        }

        private static Task FireElementAsync(ArrayRange<RenderTreeFrame> frames, int element, string eventName)
        {
            for (var i = element + 1; i < frames.Count && frames.Array[i].FrameType == RenderTreeFrameType.Attribute; i++)
            {
                var frame = frames.Array[i];
                if (frame.AttributeName != eventName) continue;
                var handler = frame.AttributeValue as MulticastDelegate;
                // Invoke the bound delegate without asking this unattached component to redraw.
                if (frame.AttributeValue is EventCallback callback)
                    handler = (MulticastDelegate?)typeof(EventCallback).GetField("Delegate", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(callback);
                if (handler is not null)
                {
                    var result = handler.DynamicInvoke(handler.Method.GetParameters().Length == 0 ? [] : [new DragEventArgs()]);
                    return result as Task ?? Task.CompletedTask;
                }

                throw new InvalidOperationException($"{eventName} is not an event callback.");
            }

            throw new InvalidOperationException($"No {eventName} on {frames.Array[element].ElementName}.");
        }
    }
}

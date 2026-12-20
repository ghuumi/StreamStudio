using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;
using StreamStudio.App.Components.Shared;
using StreamStudio.Core.Studio;

namespace StreamStudio.IntegrationTests.Components;

public sealed class SoundTrimEditorTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_end_only_trim_can_be_removed_with_the_slider_or_whole_sound(bool reset)
    {
        await using var editor = new Editor();
        await editor.Open(new SoundTrim { EndSeconds = 4 });
        Assert.Equal("4", await editor.RangeValue("end"));
        Assert.True(await editor.Disabled("Save trim"));
        Assert.False(await editor.Disabled("Use whole sound"));

        if (reset) await editor.Run("Reset");
        else await editor.Change("ChangeEnd", 10);

        Assert.False(await editor.Disabled("Save trim"));
        Assert.True(await editor.Disabled("Use whole sound"));
        Assert.Equal("10", await editor.RangeValue("end"));
        await editor.Run("Save");
        Assert.Null(Assert.Single(editor.Saved));

        await editor.Refresh(null);
        Assert.Equal("10", await editor.RangeValue("end"));
        Assert.True(await editor.Disabled("Save trim"));
        Assert.True(await editor.Disabled("Use whole sound"));
    }

    [Fact]
    public async Task Returning_to_the_saved_end_disables_save_and_undo_restores_the_saved_trim()
    {
        await using var editor = new Editor();
        var trim = new SoundTrim { EndSeconds = 4 };
        await editor.Open(trim);

        await editor.Change("ChangeEnd", 10);
        Assert.False(await editor.Disabled("Save trim"));
        await editor.Change("ChangeEnd", 4);
        Assert.Equal("4", await editor.RangeValue("end"));
        Assert.True(await editor.Disabled("Save trim"));
        await editor.Run("Save");
        Assert.Empty(editor.Saved);

        await editor.Run("Reset");
        Assert.False(await editor.Disabled("Save trim"));
        await editor.Run("Save");
        Assert.Null(Assert.Single(editor.Saved));
        await editor.Refresh(null);
        Assert.True(await editor.Disabled("Save trim"));

        await editor.Refresh(trim);
        Assert.Equal("4", await editor.RangeValue("end"));
        Assert.True(await editor.Disabled("Save trim"));
        Assert.False(await editor.Disabled("Use whole sound"));
        await editor.Run("Reset");
        Assert.False(await editor.Disabled("Save trim"));
    }

    [Fact]
    public async Task Removing_an_end_keeps_a_saved_start_and_reset_can_also_clear_the_start()
    {
        await using var editor = new Editor();
        await editor.Open(new SoundTrim { StartSeconds = 2, EndSeconds = 4 });
        await editor.Change("ChangeEnd", 10);
        Assert.False(await editor.Disabled("Save trim"));
        await editor.Run("Save");
        var saved = Assert.Single(editor.Saved);
        Assert.NotNull(saved);
        Assert.Equal(2, saved.StartSeconds);
        Assert.Null(saved.EndSeconds);

        await editor.Refresh(saved);
        Assert.True(await editor.Disabled("Save trim"));
        await editor.Run("Reset");
        Assert.False(await editor.Disabled("Save trim"));
        await editor.Run("Save");
        Assert.Equal(2, editor.Saved.Count);
        Assert.Null(editor.Saved[1]);
    }

    [Fact]
    public async Task The_whole_sound_has_no_dirty_state_when_restored()
    {
        await using var editor = new Editor();
        await editor.Open(null);
        Assert.True(await editor.Disabled("Save trim"));
        Assert.True(await editor.Disabled("Use whole sound"));

        await editor.Change("ChangeStart", 2);
        await editor.Change("ChangeEnd", 4);
        Assert.False(await editor.Disabled("Save trim"));
        await editor.Run("Reset");
        Assert.True(await editor.Disabled("Save trim"));
        Assert.True(await editor.Disabled("Use whole sound"));
        await editor.Run("Save");
        Assert.Empty(editor.Saved);
    }

    private sealed class Editor : IAsyncDisposable
    {
        private readonly ServiceProvider _services;
        private readonly HtmlRenderer _renderer;
        private readonly SoundItem _sound = new() { MediaId = "sound.wav" };
        private HtmlRootComponent _root;
        private TestEditor _component = null!;

        public List<SoundTrim?> Saved { get; } = [];

        public Editor()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddFluentUIComponents();
            services.AddSingleton<IJSRuntime>(new EditorJs());
            services.AddSingleton(this);
            _services = services.BuildServiceProvider();
            _renderer = new HtmlRenderer(_services, _services.GetRequiredService<ILoggerFactory>());
        }

        public async Task Open(SoundTrim? trim)
        {
            _sound.Trim = trim;
            await _renderer.Dispatcher.InvokeAsync(async () =>
            {
                _root = await _renderer.RenderComponentAsync<TestEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
                {
                    [nameof(SoundTrimEditor.Sound)] = _sound,
                    [nameof(SoundTrimEditor.SaveTrim)] = EventCallback.Factory.Create<SoundTrim?>(this, Saved.Add),
                }));
                await _component.Open();
            });
        }

        public Task Refresh(SoundTrim? trim) => _renderer.Dispatcher.InvokeAsync(async () =>
        {
            _sound.Trim = trim;
            await _component.Refresh(_sound);
            _component.Redraw();
        });

        public Task Change(string method, double value) => _renderer.Dispatcher.InvokeAsync(async () =>
        {
            await (Task)typeof(SoundTrimEditor).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(_component, [new ChangeEventArgs { Value = value.ToString(System.Globalization.CultureInfo.InvariantCulture) }])!;
            _component.Redraw();
        });

        public Task Run(string method) => _renderer.Dispatcher.InvokeAsync(async () =>
        {
            await (Task)typeof(SoundTrimEditor).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(_component, null)!;
            _component.Redraw();
        });

        public Task<bool> Disabled(string label) => _renderer.Dispatcher.InvokeAsync(() =>
        {
            var html = _root.ToHtmlString();
            var button = Regex.Match(html, $@"<fluent-button\b(?<attrs>[^>]*)>(?:(?!</fluent-button>).)*?{Regex.Escape(label)}", RegexOptions.Singleline);
            Assert.True(button.Success, html);
            return Regex.IsMatch(button.Groups["attrs"].Value, @"\bdisabled\b");
        });

        public Task<string> RangeValue(string id) => _renderer.Dispatcher.InvokeAsync(() =>
        {
            var html = _root.ToHtmlString();
            var range = Regex.Match(html, $@"<input\b[^>]*\bid=""sound-trim-{Regex.Escape(id)}""[^>]*>");
            Assert.True(range.Success, html);
            var value = Regex.Match(range.Value, @"\bvalue=""([^""]*)""");
            Assert.True(value.Success, range.Value);
            return value.Groups[1].Value;
        });

        public async ValueTask DisposeAsync()
        {
            await _renderer.DisposeAsync();
            await _services.DisposeAsync();
        }

        public void Attach(TestEditor component) => _component = component;
    }

    private sealed class TestEditor : SoundTrimEditor
    {
        [Inject] public Editor Owner { get; set; } = null!;

        protected override void OnInitialized()
        {
            Owner.Attach(this);
            base.OnInitialized();
        }

        public Task Open() => OnAfterRenderAsync(true);
        public Task Refresh(SoundItem sound)
        {
            Sound = sound;
            return OnParametersSetAsync();
        }

        public void Redraw() => StateHasChanged();
    }

    private sealed class EditorJs : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => InvokeAsync<T>(identifier, CancellationToken.None, args);

        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "StreamStudioSound.editorId") return ValueTask.FromResult((T)(object)1);
            if (identifier == "StreamStudioSound.loadEditor") return ValueTask.FromResult((T)(object)10d);
            return ValueTask.FromResult(default(T)!);
        }
    }
}

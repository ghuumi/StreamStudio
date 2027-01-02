using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.FluentUI.AspNetCore.Components;
using Microsoft.JSInterop;
using StreamStudio.App.Components;
using StreamStudio.App.Components.Layout;
using StreamStudio.App.Shell;

namespace StreamStudio.IntegrationTests.Updates;

public sealed class AppUpdateBannerTests
{
    [Fact]
    public async Task Status_region_is_present_before_and_after_an_update_becomes_ready()
    {
        var updates = new FakeUpdates();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddFluentUIComponents();
        var js = new FakeJs();
        services.AddSingleton<IJSRuntime>(js);
        services.AddSingleton<IUiInterop>(new UiInterop(js));
        services.AddSingleton<IAppUpdateService>(updates);
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<AppUpdateBanner>();
            var idle = root.ToHtmlString();
            Assert.Equal("", StatusContent(idle).Trim());
            AssertNoActions(idle);

            updates.SetState(new AppUpdateState(AppUpdatePhase.Ready, "1.2.3", 100));
            var ready = root.ToHtmlString();
            var status = StatusContent(ready);
            Assert.Contains("Stream Studio 1.2.3 is downloaded and ready. Restart to finish updating.", status);
            AssertNoActions(status);
            AssertButton(ready, "Restart and update");
            AssertButton(ready, "Later");

            updates.SetState(new AppUpdateState(AppUpdatePhase.Checking));
            var checking = root.ToHtmlString();
            Assert.Equal("", StatusContent(checking).Trim());
            AssertNoActions(checking);
        });
    }

    private static string StatusContent(string html)
    {
        var matches = Regex.Matches(html, @"<div\b[^>]*\brole=""status""[^>]*>(?<content>.*?)</div>\s*(?=<div\b|</section>)", RegexOptions.Singleline);
        Assert.Single(matches);
        return matches[0].Groups["content"].Value;
    }

    private static void AssertButton(string html, string label) =>
        Assert.Matches(new Regex($@"<fluent-button\b[^>]*>.*?{Regex.Escape(label)}.*?</fluent-button>", RegexOptions.Singleline), html);

    private static void AssertNoActions(string html)
    {
        Assert.DoesNotContain("Restart and update", html);
        Assert.DoesNotContain("Later", html);
        Assert.DoesNotContain("app-update-banner-actions", html);
    }

    private sealed class FakeUpdates : IAppUpdateService
    {
        public AppUpdateState State { get; private set; } = new(AppUpdatePhase.Idle);
        public event EventHandler? Changed;

        public void SetState(AppUpdateState state)
        {
            State = state;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public Task CheckNowAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CheckAutomaticallyAsync(Func<bool> isEligible, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RestartAndUpdateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeJs : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => ValueTask.FromResult(default(T)!);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(default(T)!);
    }
}

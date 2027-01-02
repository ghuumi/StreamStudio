using System.Net;
using System.Net.Http;
using StreamStudio.App.Shell;

namespace StreamStudio.IntegrationTests.Updates;

public sealed class VelopackFeedTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancelling_a_feed_read_cancels_the_underlying_request(bool bytes)
    {
        using var cancellation = new CancellationTokenSource();
        using var handler = new BlockingHandler();
        var downloader = new VelopackUpdateClient.FeedDownloader(cancellation.Token, handler);

        var read = bytes
            ? (Task)downloader.DownloadBytes("https://github.com/feed")
            : downloader.DownloadString("https://github.com/feed");
        await handler.Started.Task;
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        Assert.True(handler.Cancelled);
        Assert.Equal(0, handler.ActiveRequests);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => downloader.DownloadString("https://github.com/next"));
        Assert.Equal(1, handler.Requests);
    }

    [Fact]
    public async Task A_feed_failure_is_awaited_and_headers_are_preserved()
    {
        using var handler = new ResponseHandler();
        var downloader = new VelopackUpdateClient.FeedDownloader(CancellationToken.None, handler);

        await Assert.ThrowsAsync<HttpRequestException>(() => downloader.DownloadString(
            "https://github.com/feed", new Dictionary<string, string> { ["Accept"] = "application/json" }));

        Assert.Equal("application/json", handler.Accept);
        Assert.Equal("StreamStudio", handler.UserAgent);
    }

    private sealed class BlockingHandler : HttpMessageHandler
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Cancelled { get; private set; }
        public int ActiveRequests { get; private set; }
        public int Requests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            ActiveRequests++;
            Started.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK);
            }
            catch (OperationCanceledException)
            {
                Cancelled = true;
                throw;
            }
            finally
            {
                ActiveRequests--;
            }
        }
    }

    private sealed class ResponseHandler : HttpMessageHandler
    {
        public string? Accept { get; private set; }
        public string? UserAgent { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Accept = request.Headers.Accept.ToString();
            UserAgent = request.Headers.UserAgent.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}

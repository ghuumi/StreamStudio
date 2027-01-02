using Microsoft.Extensions.Logging;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Settings;
using StreamStudio.Core.Shell;

namespace StreamStudio.App.Shell;

internal readonly record struct UpdateRestartApproval(long StartVersion, bool Stream = false, bool Recording = false)
{
    public UpdateRestartApproval Approve(StudioBusy busy) =>
        this with
        {
            Stream = Stream || (busy & StudioBusy.Streaming) != 0,
            Recording = Recording || (busy & StudioBusy.Recording) != 0,
        };

    public bool Includes(StudioBusy busy) =>
        ((busy & StudioBusy.Streaming) == 0 || Stream)
        && ((busy & StudioBusy.Recording) == 0 || Recording);
}

internal static class UpdateRestartCommit
{
    /// <param name="beforeSchedule">Runs last, while new starts are blocked. Returning false keeps Stream Studio open.</param>
    public static async Task<bool> TryScheduleAsync(
        IStudioActivityGate activity,
        UpdateRestartApproval approval,
        Action schedule,
        Func<Task<bool>>? beforeSchedule = null)
    {
        using var block = activity.BlockNewStarts();
        if (block.PendingStarts != StudioBusy.Nothing) return false;

        var busy = activity.Busy;
        var unchangedApproval = approval.StartVersion == activity.StartVersion && approval.Includes(busy);
        if (!unchangedApproval) return false;

        if (beforeSchedule is not null && !await beforeSchedule()) return false;

        schedule();
        block.Commit();
        return true;
    }
}

internal enum UpdateObsStreamCheck { Clear, NeedsStopInObs, CouldNotEndStream }

/// <summary>
/// An update leaves OBS open, and the updater can't be called back once it's scheduled. So a stream in an OBS that Stream
/// Studio may control is ended, and seen to end, before the updater is scheduled, and an OBS stream that Stream Studio may
/// not control keeps the update from starting. The built-in engine's stream ends with the engine, during clean-up.
/// </summary>
/// <param name="endLimit">The longest the stream gets to end, five seconds unless said otherwise.</param>
/// <param name="timeAvailable">What's left of the quit's own time limit for it (the limit counts from the request).</param>
internal sealed class UpdateObsStreamGuard(
    IObsController? obs,
    Func<AppSettings> settings,
    ILogger logger,
    TimeSpan? endLimit = null,
    Func<TimeSpan>? timeAvailable = null)
{
    private static readonly TimeSpan PollEvery = TimeSpan.FromMilliseconds(50);

    /// <summary>The last check: why the update has to wait, or <see cref="UpdateObsStreamCheck.Clear"/>.</summary>
    public UpdateObsStreamCheck Result { get; private set; }

    public bool EndedStream { get; private set; }

    public async Task<bool> AllowsScheduleAsync()
    {
        Result = await CheckAsync();
        return Result == UpdateObsStreamCheck.Clear;
    }

    private async Task<UpdateObsStreamCheck> CheckAsync()
    {
        if (obs is not { Status.Streaming: true }) return UpdateObsStreamCheck.Clear;

        var current = settings();
        var builtIn = current.UsesBuiltInEngine();
        if (MainWindow.UpdateRequiresObsStop(QuitReason.Update, streaming: true, builtIn, current.Obs.ControlStreaming))
        {
            logger.LogInformation("Stream Studio stayed open: OBS is streaming and Stream Studio isn't allowed to end it.");
            return UpdateObsStreamCheck.NeedsStopInObs;
        }

        if (builtIn) return UpdateObsStreamCheck.Clear;

        var limit = endLimit ?? TimeSpan.FromSeconds(5);
        if (timeAvailable?.Invoke() is { } available && available < limit) limit = available;
        if (limit <= TimeSpan.Zero)
        {
            logger.LogWarning("Stream Studio stayed open: too little time was left to end the stream in OBS.");
            return UpdateObsStreamCheck.CouldNotEndStream;
        }

        try
        {
            using var cancel = new CancellationTokenSource(limit);
            await obs.StopStreamingAsync(cancel.Token);

            // OBS can still report the stream as running for a moment after it accepted the request.
            while (obs.Status.Streaming) await Task.Delay(PollEvery, cancel.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Stream Studio stayed open: the stream in OBS didn't end.");
            return UpdateObsStreamCheck.CouldNotEndStream;
        }

        // A lost connection reads as not streaming too, but then nobody saw the stream end.
        if (obs.Status.State != ObsConnectionState.Connected)
        {
            logger.LogWarning("Stream Studio stayed open: the connection to OBS dropped before the stream was seen to end.");
            return UpdateObsStreamCheck.CouldNotEndStream;
        }

        EndedStream = true;
        return UpdateObsStreamCheck.Clear;
    }
}

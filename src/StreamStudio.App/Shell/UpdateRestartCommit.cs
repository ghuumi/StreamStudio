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
    public static bool TrySchedule(
        IStudioActivityGate activity,
        UpdateRestartApproval approval,
        Action schedule)
    {
        using var block = activity.BlockNewStarts();
        if (block.PendingStarts != StudioBusy.Nothing) return false;

        var busy = activity.Busy;
        var unchangedApproval = approval.StartVersion == activity.StartVersion && approval.Includes(busy);
        if (!unchangedApproval) return false;

        schedule();
        block.Commit();
        return true;
    }
}

using Microsoft.Extensions.DependencyInjection;
using StreamStudio.Core.Common;
using StreamStudio.Core.Obs;
using StreamStudio.Core.Recording;
using StreamStudio.Core.Relay;

namespace StreamStudio.Core.Shell;

/// <summary>What is running that a settings change or an undo must not interrupt.</summary>
[Flags]
public enum StudioBusy { Nothing, Streaming, Recording }

/// <summary>
/// One answer to "is something running that a settings change or an undo must not interrupt?".
/// <see cref="INotifyChanged.Changed"/> is raised when the stream or a recording starts or stops, so a page that shows
/// or locks things by it can redraw.
/// </summary>
public interface IStudioActivity : INotifyChanged
{
    StudioBusy Busy { get; }

    bool IsBusy => Busy != StudioBusy.Nothing;
}

/// <summary>Coordinates starts with the final update-restart commit, so no in-app session can slip between its checks and the updater.</summary>
public interface IStudioActivityGate : IStudioActivity
{
    /// <summary>Changes whenever a new stream or recording start is admitted, including one that later fails.</summary>
    long StartVersion { get; }

    /// <summary>Admits a start and returns a lease held until its initial work has finished.</summary>
    bool TryBeginStart(StudioBusy kind, out IDisposable? lease);

    /// <summary>Blocks later starts while the returned lease protects the final commit.</summary>
    IStudioStartBlock BlockNewStarts();
}

public interface IStudioStartBlock : IDisposable
{
    /// <summary>Starts admitted before the block, but not finished when it was made.</summary>
    StudioBusy PendingStarts { get; }

    /// <summary>Keeps starts blocked after disposal because the update has committed.</summary>
    void Commit();
}

/// <summary>Busy while the stream is live, her own OBS is streaming, or a recording is being made (here, or on the Record page).</summary>
internal sealed class StudioActivity(IServiceProvider services) : IStudioActivityGate
{
    private readonly Lock _gate = new();
    private EventHandler? _changed;
    private bool _watching;
    private bool _startsBlocked;
    private int _streamStarts;
    private int _recordingStarts;
    private long _startVersion;

    // Watching starts with the first listener, so building this doesn't pull in every service it looks at.
    public event EventHandler? Changed
    {
        add
        {
            lock (_gate) _changed += value;
            Watch();
        }
        remove
        {
            lock (_gate) _changed -= value;
        }
    }

    private void Watch()
    {
        lock (_gate)
        {
            if (_watching) return;
            _watching = true;
        }

        if (services.GetService<IRelayEngine>() is { } relay) relay.StatusChanged += Raise;
        if (services.GetService<IObsController>() is { } obs) obs.StatusChanged += Raise;
        if (services.GetService<IStreamRecording>() is { } recording) recording.Changed += Raise;
        if (services.GetService<IOfflineRecording>() is { } offline) offline.Changed += Raise;
    }

    private void Raise(object? sender, EventArgs e)
    {
        EventHandler? handlers;
        lock (_gate) handlers = _changed;
        handlers?.Invoke(this, EventArgs.Empty);
    }

    public StudioBusy Busy => BusyNow(
        services.GetService<IRelayEngine>()?.Status.Phase ?? RelayPhase.Stopped,
        services.GetService<IObsController>()?.Status.Streaming ?? false,
        services.GetService<IStreamRecording>()?.Status.Phase ?? StreamRecordingPhase.Idle,
        services.GetService<IOfflineRecording>()?.Status.Active ?? false);

    public long StartVersion { get { lock (_gate) return _startVersion; } }

    public bool TryBeginStart(StudioBusy kind, out IDisposable? lease)
    {
        if (kind is not (StudioBusy.Streaming or StudioBusy.Recording))
            throw new ArgumentOutOfRangeException(nameof(kind));

        lock (_gate)
        {
            if (_startsBlocked)
            {
                lease = null;
                return false;
            }

            if (kind == StudioBusy.Streaming) _streamStarts++;
            else _recordingStarts++;
            _startVersion++;
            lease = new StartLease(this, kind);
            return true;
        }
    }

    public IStudioStartBlock BlockNewStarts()
    {
        lock (_gate)
        {
            if (_startsBlocked)
                throw new InvalidOperationException("New studio sessions are already blocked.");

            _startsBlocked = true;
            var pending = StudioBusy.Nothing;
            if (_streamStarts > 0) pending |= StudioBusy.Streaming;
            if (_recordingStarts > 0) pending |= StudioBusy.Recording;
            return new StartBlock(this, pending);
        }
    }

    private void EndStart(StudioBusy kind)
    {
        lock (_gate)
        {
            if (kind == StudioBusy.Streaming) _streamStarts--;
            else _recordingStarts--;
        }
    }

    private void ReleaseStartBlock()
    {
        lock (_gate) _startsBlocked = false;
    }

    private sealed class StartLease(StudioActivity owner, StudioBusy kind) : IDisposable
    {
        private int _disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0) owner.EndStart(kind);
        }
    }

    private sealed class StartBlock(StudioActivity owner, StudioBusy pendingStarts) : IStudioStartBlock
    {
        private int _state;
        public StudioBusy PendingStarts { get; } = pendingStarts;

        public void Commit() => Interlocked.CompareExchange(ref _state, 1, 0);

        public void Dispose()
        {
            if (Interlocked.CompareExchange(ref _state, 2, 0) == 0) owner.ReleaseStartBlock();
        }
    }

    internal static StudioBusy BusyNow(RelayPhase relay, bool obsStreaming, StreamRecordingPhase recording, bool offlineRecording)
    {
        if (relay == RelayPhase.Live || obsStreaming) return StudioBusy.Streaming;
        return offlineRecording || recording is StreamRecordingPhase.Starting or StreamRecordingPhase.Recording or StreamRecordingPhase.Finishing
            ? StudioBusy.Recording
            : StudioBusy.Nothing;
    }
}

/// <summary>
/// A stream start that was accepted but isn't in <see cref="IStudioActivity.Busy"/> yet, because the output is still
/// connecting. It keeps the start's lease, so an update can't end that stream unconfirmed in the meantime, until
/// whoever sees the stream show up or end releases it, or <c>limit</c> passes (so it can never hold an update back for good).
/// </summary>
internal sealed class PendingStart : IDisposable
{
    public static readonly TimeSpan DefaultLimit = TimeSpan.FromSeconds(30);

    private IDisposable? _lease;
    private ITimer? _expiry;

    public PendingStart(IDisposable lease, TimeSpan limit, TimeProvider? time = null)
    {
        _lease = lease;
        _expiry = (time ?? TimeProvider.System).CreateTimer(static state => ((PendingStart)state!).Dispose(), this, limit, Timeout.InfiniteTimeSpan);
        // Released while the timer was being made (a tiny limit, or another thread): don't leave it behind.
        if (IsReleased) Dispose();
    }

    public bool IsReleased => Volatile.Read(ref _lease) is null;

    /// <summary>Ends the start's lease. Only the first call does anything, so every place that sees the stream show up or end can call it.</summary>
    public void Dispose()
    {
        Interlocked.Exchange(ref _lease, null)?.Dispose();
        Interlocked.Exchange(ref _expiry, null)?.Dispose();
    }
}

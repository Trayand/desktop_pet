using System.Collections.Concurrent;
using DesktopPet.Core.Shell;
using Windows.Win32;
using Windows.Win32.System.Com;

namespace DesktopPet.Platform.Windows.Shell;

/// <summary>Result of one bounded worker call. Value is meaningful only when Failure is None.</summary>
public readonly record struct ShellCall<T>(ShellFailure Failure, T? Value);

/// <summary>
/// The one dedicated STA thread that owns every desktop-shell COM object (D-17). A caller waits at most the call timeout
/// (250 ms by default); a job that is still running is never started twice. A worker whose job is older than the hung
/// threshold (2 s by default) is abandoned (its thread exits when/if the job ever returns) and replaced; after the
/// abandonment cap (two) every call returns Abandoned without creating a thread. The thread is created lazily on the
/// first Run. CoSetCallTimeout is deliberately not relied on (research T-8). Nothing is logged here.
/// </summary>
public sealed class ShellWorker : IDisposable
{
    private sealed class Item
    {
        public Func<object?> Job = null!;
        public object? Result;
        public bool Failed;
        public readonly ManualResetEventSlim Done = new(false);
        public long EnqueuedAt;
    }

    private sealed class Lane
    {
        public readonly BlockingCollection<Item> Queue = new();
        public volatile bool Abandoned;
    }

    private readonly string _name;
    private readonly int _abandonCap;
    private readonly TimeSpan _callTimeout;
    private readonly TimeSpan _hungAfter;
    private readonly bool _comInit;
    private readonly object _gate = new();

    private Lane? _lane;
    private Item? _inFlight;
    private int _abandoned;
    private long _jobsEnqueued;
    private bool _disposed;

    public ShellWorker(string name, int abandonCap = 2, TimeSpan? callTimeout = null, TimeSpan? hungAfter = null, bool comInit = true)
    {
        _name = name;
        _abandonCap = abandonCap;
        _callTimeout = callTimeout ?? TimeSpan.FromMilliseconds(250);
        _hungAfter = hungAfter ?? TimeSpan.FromSeconds(2);
        _comInit = comInit;
    }

    public int AbandonedCount => Volatile.Read(ref _abandoned);
    public long JobsEnqueued => Interlocked.Read(ref _jobsEnqueued);

    public ShellCall<T> Run<T>(Func<T> job)
    {
        Item item;
        lock (_gate)
        {
            if (_disposed || _abandoned >= _abandonCap) return new ShellCall<T>(ShellFailure.Abandoned, default);

            if (_inFlight is { } busy)
            {
                if (busy.Done.IsSet)
                {
                    _inFlight = null;
                }
                else if (Elapsed(busy.EnqueuedAt) < _hungAfter)
                {
                    return new ShellCall<T>(ShellFailure.Timeout, default);
                }
                else
                {
                    // Hung: abandon this thread. It exits on its own if the job ever returns.
                    if (_lane is { } dead)
                    {
                        dead.Abandoned = true;
                        dead.Queue.CompleteAdding();
                    }
                    _lane = null;
                    _inFlight = null;
                    _abandoned++;
                    if (_abandoned >= _abandonCap) return new ShellCall<T>(ShellFailure.Abandoned, default);
                }
            }

            _lane ??= StartLane();
            item = new Item { Job = () => job(), EnqueuedAt = Environment.TickCount64 };
            _inFlight = item;
            Interlocked.Increment(ref _jobsEnqueued);
            _lane.Queue.Add(item);
        }

        if (!item.Done.Wait(_callTimeout)) return new ShellCall<T>(ShellFailure.Timeout, default);
        if (item.Failed) return new ShellCall<T>(ShellFailure.NotReady, default);
        return new ShellCall<T>(ShellFailure.None, item.Result is T v ? v : default);
    }

    private static TimeSpan Elapsed(long startTick) => TimeSpan.FromMilliseconds(Environment.TickCount64 - startTick);

    private Lane StartLane()
    {
        var lane = new Lane();
        var thread = new Thread(() => Loop(lane))
        {
            IsBackground = true,
            Name = _name,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return lane;
    }

    private unsafe void Loop(Lane lane)
    {
        bool inited = false;
        if (_comInit)
        {
            try
            {
                inited = PInvoke.CoInitializeEx(null, COINIT.COINIT_APARTMENTTHREADED).Succeeded;
            }
            catch (Exception)
            {
                inited = false;
            }
        }

        try
        {
            foreach (var item in lane.Queue.GetConsumingEnumerable())
            {
                try
                {
                    item.Result = item.Job();
                }
                catch (Exception)
                {
                    item.Failed = true; // exception swallowed on purpose: no message is captured or logged
                }
                item.Done.Set();
                if (lane.Abandoned) break;
            }
        }
        finally
        {
            if (inited)
            {
                try { PInvoke.CoUninitialize(); } catch (Exception) { /* nothing to do */ }
            }
        }
    }

    /// <summary>Idempotent; never joins the worker thread, so a hung Explorer call cannot block it.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            if (_lane is { } lane)
            {
                lane.Abandoned = true;
                try { lane.Queue.CompleteAdding(); } catch (ObjectDisposedException) { /* already gone */ }
            }
            _lane = null;
        }
    }
}

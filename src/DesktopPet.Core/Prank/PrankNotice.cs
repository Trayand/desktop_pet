using DesktopPet.Core.Settings;

namespace DesktopPet.Core.Prank;

public enum PrankNoticeKind { StartupRestored, StartupRestorePending, JournalRejected }

/// <summary>A user-visible event from the prank coordinator. Carries counts only, never icon names, window titles or hashes (D-17).</summary>
public sealed record PrankNotice(PrankNoticeKind Kind, RestoreCounts Counts);

/// <summary>
/// Notice queue with a backlog-on-subscribe guarantee (the Phase 6 raised-before-subscribe bug class):
/// a notice published while nobody is subscribed is queued (cap 8, oldest dropped) and delivered, once,
/// to the first subscriber. Handler exceptions are swallowed. Single logical thread; the lock only guards the lists.
/// </summary>
public sealed class PrankNoticeQueue
{
    public const int Capacity = 8;

    private readonly object _gate = new();
    private readonly List<Action<PrankNotice>> _handlers = new();
    private readonly Queue<PrankNotice> _backlog = new();

    public int BacklogCount
    {
        get { lock (_gate) return _backlog.Count; }
    }

    public void Publish(PrankNotice notice)
    {
        Action<PrankNotice>[] targets;
        lock (_gate)
        {
            if (_handlers.Count == 0)
            {
                _backlog.Enqueue(notice);
                while (_backlog.Count > Capacity) _backlog.Dequeue();
                return;
            }

            targets = _handlers.ToArray();
        }

        foreach (var h in targets) Invoke(h, notice);
    }

    public IDisposable Subscribe(Action<PrankNotice> handler)
    {
        PrankNotice[] pending;
        lock (_gate)
        {
            _handlers.Add(handler);
            pending = _backlog.ToArray();
            _backlog.Clear();
        }

        foreach (var n in pending) Invoke(handler, n);
        return new Subscription(this, handler);
    }

    private static void Invoke(Action<PrankNotice> h, PrankNotice n)
    {
        try { h(n); }
        catch { /* a faulty subscriber must never break the coordinator */ }
    }

    private void Remove(Action<PrankNotice> h)
    {
        lock (_gate) _handlers.Remove(h);
    }

    private sealed class Subscription : IDisposable
    {
        private PrankNoticeQueue? _owner;
        private readonly Action<PrankNotice> _handler;

        public Subscription(PrankNoticeQueue owner, Action<PrankNotice> handler)
        {
            _owner = owner;
            _handler = handler;
        }

        public void Dispose()
        {
            _owner?.Remove(_handler);
            _owner = null;
        }
    }
}

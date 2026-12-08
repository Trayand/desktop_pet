namespace DesktopPet.Core.Multi;

/// <summary>
/// D-22 / D-38: merges the per-pet loop requests into the single one-shot loop request. Each slot stores an ABSOLUTE deadline
/// (clock now plus the requested wait; null means no deadline). A flush asks the sink for the minimum of the non-null deadlines
/// minus now (clamped at zero), or null when every slot is null. Outside a batch every Schedule or Release flushes immediately;
/// inside a batch the flush is deferred to the outermost EndBatch and sent only when at least one Schedule or Release call
/// happened (call-based, never value inequality). Holds no Win32 type; the sink and clock are injected.
/// </summary>
public sealed class LoopDeadlineMerge
{
    /// <summary>Retry wait a failing pet requests on its own slot (the old catch reschedule).</summary>
    public static readonly TimeSpan RetryWait = TimeSpan.FromMilliseconds(100);

    private readonly Action<TimeSpan?> _sink;
    private readonly Func<TimeSpan> _clock;
    private readonly List<Slot> _slots = new();
    private int _depth;
    private bool _changed;

    public LoopDeadlineMerge(Action<TimeSpan?> sink, Func<TimeSpan> clock)
    {
        _sink = sink;
        _clock = clock;
    }

    /// <summary>The last value handed to the sink (the merged wait), null before the first flush or when all slots are null.</summary>
    public TimeSpan? LastRequested { get; private set; }

    public Slot CreateSlot()
    {
        var s = new Slot(this);
        _slots.Add(s);
        return s;
    }

    public void BeginBatch() => _depth++;

    public void EndBatch()
    {
        if (_depth == 0) return;
        if (--_depth > 0) return;
        if (!_changed) return;
        _changed = false;
        Flush(_clock());
    }

    /// <summary>
    /// ScheduleAll failure path (B2): each item runs in its own try; a failure is reported through onFailure and the failing
    /// pet's own slot requests retryWait (also when onFailure throws); EndBatch always runs.
    /// </summary>
    public void ScheduleBatch(IReadOnlyList<(Slot Slot, Action Schedule)> items, Action<Exception> onFailure, TimeSpan retryWait)
    {
        BeginBatch();
        try
        {
            foreach (var (slot, schedule) in items)
            {
                try
                {
                    schedule();
                }
                catch (Exception ex)
                {
                    try { onFailure(ex); }
                    finally { slot.Schedule(retryWait); }
                }
            }
        }
        finally
        {
            EndBatch();
        }
    }

    private void Touched(TimeSpan now)
    {
        if (_depth > 0) { _changed = true; return; }
        Flush(now);
    }

    private void Flush(TimeSpan now)
    {
        TimeSpan? min = null;
        foreach (var s in _slots)
        {
            if (s.Deadline is not { } d) continue;
            if (min is null || d < min.Value) min = d;
        }
        TimeSpan? wait = null;
        if (min is { } m)
        {
            var rem = m - now;
            wait = rem < TimeSpan.Zero ? TimeSpan.Zero : rem;
        }
        LastRequested = wait;
        _sink(wait);
    }

    /// <summary>One pet's request slot.</summary>
    public sealed class Slot
    {
        private readonly LoopDeadlineMerge _owner;
        private bool _released;

        internal Slot(LoopDeadlineMerge owner) => _owner = owner;

        /// <summary>Absolute deadline on the merge clock; null = none.</summary>
        public TimeSpan? Deadline { get; private set; }

        public void Schedule(TimeSpan? wait)
        {
            if (_released) return;
            var now = _owner._clock();
            Deadline = wait is { } w ? now + w : null;
            _owner.Touched(now);
        }

        /// <summary>Drops the slot (pet removed or disposed) and re-flushes; later Schedule calls are ignored.</summary>
        public void Release()
        {
            if (_released) return;
            _released = true;
            Deadline = null;
            _owner._slots.Remove(this);
            _owner.Touched(_owner._clock());
        }
    }
}

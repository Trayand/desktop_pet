namespace DesktopPet.Core.Packs;

/// <summary>
/// Pure byte accounting and LRU eviction policy for the rendered-frame cache (D-16). No I/O, no clock: recency is an
/// internal counter. An entry owns one or more payloads; payloads with the same id are shared and counted once
/// (reference counted). Pinned entries are never returned by <see cref="EvictFor"/>.
/// Invariant: after <see cref="EvictFor"/> and admission, ResidentBytes &lt;= Budget unless pinned entries alone exceed it.
/// </summary>
public sealed class FrameBudget
{
    private sealed class Entry
    {
        public required List<object> Payloads;
        public bool Pinned;
        public long Stamp;
    }

    private readonly Dictionary<object, Entry> _entries = new();
    private readonly Dictionary<object, (long Bytes, int Refs)> _payloads = new();
    private long _clock;

    public FrameBudget(long budget)
    {
        if (budget < 1) throw new ArgumentOutOfRangeException(nameof(budget));
        Budget = budget;
    }

    public long Budget { get; private set; }

    /// <summary>
    /// Changes the limit (D-26). A smaller limit evicts least recently used non-pinned entries and returns the removed keys;
    /// a larger one evicts nothing. Never throws: values below 1 are clamped to 1. Pinned entries may keep ResidentBytes above the limit.
    /// </summary>
    public IReadOnlyList<object> SetBudget(long budget)
    {
        Budget = Math.Max(1, budget);
        return EvictFor(0);
    }

    /// <summary>Bytes of all resident payloads, each shared payload counted once.</summary>
    public long ResidentBytes { get; private set; }

    public int Count => _entries.Count;

    public bool Contains(object key) => _entries.ContainsKey(key);

    /// <summary>True while at least one entry still references the payload.</summary>
    public bool IsPayloadResident(object payloadId) => _payloads.ContainsKey(payloadId);

    /// <summary>Registers an entry with one private payload. Returns false when the key already exists.</summary>
    public bool TryAdd(object key, long bytes, bool pinned) =>
        TryAdd(key, [(new object(), bytes)], pinned);

    /// <summary>Registers an entry made of (payload id, bytes) pairs; ids already resident add no bytes.</summary>
    public bool TryAdd(object key, IReadOnlyList<(object PayloadId, long Bytes)> payloads, bool pinned)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(payloads);
        if (payloads.Count == 0) throw new ArgumentException("An entry needs at least one payload", nameof(payloads));
        foreach (var (_, bytes) in payloads)
            if (bytes <= 0) throw new ArgumentOutOfRangeException(nameof(payloads), "Payload bytes must be positive");
        if (_entries.ContainsKey(key)) return false;

        var ids = new List<object>(payloads.Count);
        foreach (var (id, bytes) in payloads)
        {
            if (ids.Contains(id)) continue; // the same payload twice inside one entry counts once
            ids.Add(id);
            if (_payloads.TryGetValue(id, out var p)) _payloads[id] = (p.Bytes, p.Refs + 1);
            else { _payloads[id] = (bytes, 1); ResidentBytes += bytes; }
        }
        _entries[key] = new Entry { Payloads = ids, Pinned = pinned, Stamp = ++_clock };
        return true;
    }

    public void Touch(object key)
    {
        if (_entries.TryGetValue(key, out var e)) e.Stamp = ++_clock;
    }

    public void SetPinned(object key, bool pinned)
    {
        if (_entries.TryGetValue(key, out var e)) e.Pinned = pinned;
    }

    public void Remove(object key)
    {
        if (!_entries.Remove(key, out var e)) return;
        foreach (var id in e.Payloads)
        {
            var (bytes, refs) = _payloads[id];
            if (refs <= 1) { _payloads.Remove(id); ResidentBytes -= bytes; }
            else _payloads[id] = (bytes, refs - 1);
        }
    }

    /// <summary>
    /// Removes least recently used non-pinned entries until ResidentBytes + incomingBytes fits the budget, and returns
    /// the removed keys so the owner can drop the data. Stops early when only pinned entries remain.
    /// </summary>
    public IReadOnlyList<object> EvictFor(long incomingBytes)
    {
        var evicted = new List<object>();
        if (incomingBytes < 0) incomingBytes = 0;
        while (ResidentBytes + incomingBytes > Budget)
        {
            object? victim = null;
            var best = long.MaxValue;
            foreach (var (k, e) in _entries)
                if (!e.Pinned && e.Stamp < best) { best = e.Stamp; victim = k; }
            if (victim is null) break;
            Remove(victim);
            evicted.Add(victim);
        }
        return evicted;
    }
}

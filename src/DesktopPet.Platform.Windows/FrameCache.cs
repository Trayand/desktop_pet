using System.Security.Cryptography;
using DesktopPet.Core.Packs;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Cache tuning (D-16). ByteBudget caps resident rendered bytes. FlipOnPresent stores no mirrored strip and flips on
/// demand with a one-entry memo; the default is true because the 09-00 spike recorded FLIP_ON_PRESENT: YES
/// (3x flip median 0.059 ms, below the 0.1 ms threshold).
/// </summary>
public sealed record FrameCacheOptions(long ByteBudget = 40 * 1024 * 1024, bool FlipOnPresent = true);

/// <summary>
/// Premultiplied frames keyed by (animation, mirror, scale), bounded by a rendered-byte LRU (D-16): at most
/// <see cref="MaxScales"/> scales, identical rendered frames shared by pixel hash with reference counting, the required
/// strips (idle, walk, held, unmirrored) pinned for the current scale, mirrors built lazily from the unmirrored frames.
/// The worst case is a re-decode, never growth.
/// Thread model (D-26): UI thread only, one cache per pet, never shared across threads; there are no locks by design.
/// </summary>
public sealed class FrameCache
{
    public const int MaxScales = 2;

    private readonly record struct StripKey(string Animation, bool Mirror, double Scale);

    private readonly LoadedPack _pack;
    private readonly FrameCacheOptions _options;
    private readonly FrameBudget _budget;
    private readonly Dictionary<StripKey, FrameBuffer[]> _strips = new();
    private readonly Dictionary<double, long> _scaleStamps = new();
    private readonly Dictionary<string, List<FrameBuffer>> _dedupe = new();
    private long _clock;
    private double _currentScale = double.NaN;
    private FrameBuffer? _memoSource;
    private FrameBuffer? _memoFlipped;

    public FrameCache(LoadedPack pack, FrameCacheOptions? options = null)
    {
        _pack = pack ?? throw new ArgumentNullException(nameof(pack));
        _options = options ?? new FrameCacheOptions();
        _budget = new FrameBudget(_options.ByteBudget);
    }

    public int CachedScaleCount => _scaleStamps.Count;

    /// <summary>Unique rendered bytes currently held (shared frames counted once; the flip memo is not included).</summary>
    public long ResidentBytes => _budget.ResidentBytes;

    /// <summary>Number of strip decodes from disk since construction.</summary>
    public int DecodeCount { get; private set; }

    /// <summary>Number of strips dropped by the byte budget or by the scale cap.</summary>
    public int EvictionCount { get; private set; }

    /// <summary>
    /// Changes the rendered-byte budget (D-26, <see cref="FrameBudgetPolicy"/>). Shrinking evicts least recently used non-pinned
    /// strips (pinned strips of the current scale stay, so ResidentBytes can stay above the limit by at most the pinned bytes);
    /// growing evicts nothing. Never throws.
    /// </summary>
    public void SetByteBudget(long bytes)
    {
        foreach (var k in _budget.SetBudget(bytes))
        {
            Drop((StripKey)k);
            EvictionCount++;
        }
    }

    /// <summary>Validated frame count for the animation (unknown names resolve to idle, D-07).</summary>
    public int FrameCount(string animation) => _pack.FrameCounts[_pack.ResolveAnimation(animation)];

    public FrameBuffer Get(string animation, int index, bool mirror, double scale)
    {
        var name = _pack.ResolveAnimation(animation);
        if (mirror && _options.FlipOnPresent)
        {
            var src = GetStrip(name, false, scale);
            if ((uint)index >= (uint)src.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return FlipMemo(src[index]);
        }
        var frames = GetStrip(name, mirror, scale);
        if ((uint)index >= (uint)frames.Length) throw new ArgumentOutOfRangeException(nameof(index));
        return frames[index];
    }

    /// <summary>Loads the required animations (unmirrored only) so art errors surface at startup.</summary>
    public void Preload(double scale)
    {
        foreach (var name in PackLimits.RequiredAnimations)
            GetStrip(name, false, scale);
    }

    private FrameBuffer FlipMemo(FrameBuffer source)
    {
        if (ReferenceEquals(_memoSource, source) && _memoFlipped is not null) return _memoFlipped;
        _memoFlipped = FrameLoader.FlipHorizontal(source);
        _memoSource = source;
        return _memoFlipped;
    }

    private FrameBuffer[] GetStrip(string name, bool mirror, double scale)
    {
        if (!(scale > 0) || double.IsInfinity(scale)) throw new ArgumentOutOfRangeException(nameof(scale));
        TouchScale(scale);

        var key = new StripKey(name, mirror, scale);
        if (_strips.TryGetValue(key, out var hit))
        {
            _budget.Touch(key);
            return hit;
        }

        FrameBuffer[] raw;
        if (mirror)
        {
            var source = GetStrip(name, false, scale);
            var flipped = new Dictionary<FrameBuffer, FrameBuffer>(ReferenceEqualityComparer.Instance);
            raw = new FrameBuffer[source.Length];
            for (var i = 0; i < source.Length; i++)
            {
                if (!flipped.TryGetValue(source[i], out var f)) flipped[source[i]] = f = FrameLoader.FlipHorizontal(source[i]);
                raw[i] = f;
            }
        }
        else
        {
            var def = _pack.Manifest.Animations[name];
            raw = FrameLoader.LoadStrip(
                Path.Combine(_pack.RootDir, def.File),
                _pack.Manifest.FrameWidth, _pack.Manifest.FrameHeight,
                _pack.FrameCounts[name], scale, false);
            DecodeCount++;
        }
        return Admit(key, raw);
    }

    private static bool IsPinnedKey(StripKey key, double current) =>
        !key.Mirror && key.Scale == current && Array.IndexOf(PackLimits.RequiredAnimations, key.Animation) >= 0;

    private void TouchScale(double scale)
    {
        if (!_scaleStamps.ContainsKey(scale) && _scaleStamps.Count >= MaxScales)
        {
            var oldest = _scaleStamps.MinBy(kv => kv.Value).Key;
            _scaleStamps.Remove(oldest);
            foreach (var key in _strips.Keys.Where(k => k.Scale == oldest).ToList())
            {
                _budget.Remove(key);
                Drop(key);
                EvictionCount++;
            }
        }
        _scaleStamps[scale] = ++_clock;

        if (_currentScale != scale)
        {
            _currentScale = scale;
            foreach (var key in _strips.Keys) _budget.SetPinned(key, IsPinnedKey(key, scale));
        }
    }

    /// <summary>Forgets a strip's frames and purges dedupe entries whose payload is no longer resident.</summary>
    private void Drop(StripKey key)
    {
        if (!_strips.Remove(key, out var frames)) return;
        foreach (var f in frames)
        {
            if (_budget.IsPayloadResident(f)) continue;
            var hk = HashKey(f);
            if (_dedupe.TryGetValue(hk, out var list))
            {
                list.Remove(f);
                if (list.Count == 0) _dedupe.Remove(hk);
            }
        }
    }

    private static string HashKey(FrameBuffer f) =>
        f.Width + "x" + f.Height + ":" + Convert.ToHexString(SHA256.HashData(f.Bgra));

    /// <summary>
    /// Dedupes the raw frames (SHA-256 plus length, then a full byte compare before sharing, T-09-08-04), evicts until
    /// the genuinely new bytes fit, and registers the strip.
    /// </summary>
    private FrameBuffer[] Admit(StripKey key, FrameBuffer[] raw)
    {
        var hashes = raw.Select(HashKey).ToArray();
        FrameBuffer[] final;
        List<(object, long)> payloads;
        while (true)
        {
            final = new FrameBuffer[raw.Length];
            payloads = new List<(object, long)>();
            var local = new Dictionary<string, List<FrameBuffer>>();
            long incoming = 0;
            for (var i = 0; i < raw.Length; i++)
            {
                var f = raw[i];
                var hk = hashes[i];
                var existing = Find(_dedupe, hk, f) ?? Find(local, hk, f);
                if (existing is null)
                {
                    existing = f;
                    if (!local.TryGetValue(hk, out var l)) local[hk] = l = new List<FrameBuffer>();
                    l.Add(f);
                }
                final[i] = existing;
            }
            foreach (var f in final.Distinct(ReferenceEqualityComparer.Instance).Cast<FrameBuffer>())
            {
                payloads.Add((f, f.Bgra.Length));
                if (!_budget.IsPayloadResident(f)) incoming += f.Bgra.Length;
            }
            var evicted = _budget.EvictFor(incoming);
            if (evicted.Count == 0) break;
            foreach (var k in evicted)
            {
                Drop((StripKey)k);
                EvictionCount++;
            }
        }

        _budget.TryAdd(key, payloads.Select(p => (p.Item1, p.Item2)).ToList(), IsPinnedKey(key, _currentScale));
        for (var i = 0; i < final.Length; i++)
        {
            if (!_dedupe.TryGetValue(hashes[i], out var list)) _dedupe[hashes[i]] = list = new List<FrameBuffer>();
            if (!list.Contains(final[i])) list.Add(final[i]);
        }
        _strips[key] = final;
        return final;
    }

    private static FrameBuffer? Find(Dictionary<string, List<FrameBuffer>> table, string hk, FrameBuffer f)
    {
        if (!table.TryGetValue(hk, out var list)) return null;
        foreach (var c in list)
            if (c.Width == f.Width && c.Height == f.Height && c.Bgra.AsSpan().SequenceEqual(f.Bgra)) return c;
        return null;
    }
}

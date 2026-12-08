namespace DesktopPet.Core.Expression;

using DesktopPet.Core.Packs;

/// <summary>
/// Seeded weighted variant picker (LIFE-02). Integer weights, r = rng.Next(total), then walk the list.
/// Never returns the same animation twice in a row for one action key when another eligible candidate exists.
/// Per-pet instance, no static state, no clock. Called once per action start; there is no per-tick API.
/// </summary>
public sealed class VariantPicker
{
    private readonly Random _rng;
    private readonly Dictionary<string, string> _lastPicked = new(StringComparer.Ordinal);

    public VariantPicker(Random rng)
    {
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
    }

    /// <summary>Returns the chosen animation name, or null when there is no eligible candidate.</summary>
    public string? Pick(IReadOnlyList<VariantDef> candidates, string actionKey, IReadOnlySet<string>? broken)
    {
        if (candidates is null || candidates.Count == 0) return null;

        var eligible = new List<VariantDef>(candidates.Count);
        foreach (var c in candidates)
        {
            if (c is null || string.IsNullOrEmpty(c.Animation)) continue;
            if (broken is not null && broken.Contains(c.Animation)) continue;
            eligible.Add(c);
        }
        if (eligible.Count == 0) return null;

        _lastPicked.TryGetValue(actionKey ?? string.Empty, out var last);
        var pool = eligible;
        if (last is not null)
        {
            var withoutLast = eligible.FindAll(c => !string.Equals(c.Animation, last, StringComparison.Ordinal));
            if (withoutLast.Count > 0) pool = withoutLast;
        }

        long total = 0;
        foreach (var c in pool) total += Weight(c);

        // Random.Next(int) cannot take a long; weights are validated to <= 100 so total fits, but clamp defensively.
        int bound = (int)Math.Min(total, int.MaxValue);
        long r = _rng.Next(bound);
        string chosen = pool[^1].Animation;
        foreach (var c in pool)
        {
            r -= Weight(c);
            if (r < 0) { chosen = c.Animation; break; }
        }

        _lastPicked[actionKey ?? string.Empty] = chosen;
        return chosen;
    }

    private static long Weight(VariantDef c) => c.Weight < 1 ? 1 : c.Weight;
}

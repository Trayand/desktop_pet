namespace DesktopPet.Core.Playful;

/// <summary>The closed set of coarse reactions (D-09). The dodge is not a reaction kind.</summary>
public enum ReactionKind { MorningGreeting, NightGreeting, LowBattery, WindowBurst, WindowClosed }

/// <summary>
/// Rolling reaction budget (D-11): at most 6 granted reactions per hour across kinds, plus per-kind
/// limits for battery and windows. A denied call records nothing. Pure: only injected TimeSpan values.
/// </summary>
public sealed class ReactionLimiter
{
    public const int GlobalPerHour = 6;
    public static readonly TimeSpan BatteryCooldown = TimeSpan.FromHours(2);
    public static readonly TimeSpan WindowCooldown = TimeSpan.FromMinutes(15);
    public const int WindowPerHour = 4;

    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    private readonly List<TimeSpan> _all = new();
    private readonly List<TimeSpan> _windows = new();
    private TimeSpan? _lastBattery;

    public bool TryAcquire(ReactionKind kind, TimeSpan now)
    {
        Prune(_all, now);
        Prune(_windows, now);

        if (_all.Count >= GlobalPerHour) return false;

        switch (kind)
        {
            case ReactionKind.LowBattery:
                if (_lastBattery is { } b && now - b < BatteryCooldown) return false;
                break;
            case ReactionKind.WindowBurst:
            case ReactionKind.WindowClosed:
                if (_windows.Count >= WindowPerHour) return false;
                if (_windows.Count > 0 && now - _windows[^1] < WindowCooldown) return false;
                break;
        }

        _all.Add(now);
        if (kind == ReactionKind.LowBattery) _lastBattery = now;
        if (kind is ReactionKind.WindowBurst or ReactionKind.WindowClosed) _windows.Add(now);
        return true;
    }

    private static void Prune(List<TimeSpan> grants, TimeSpan now)
    {
        // A grant "in the future" (clock moved back) is never pruned, so it cannot give extra budget.
        grants.RemoveAll(t => now - t >= Hour);
    }
}

/// <summary>Quiet-time rule for reaction bubbles (D-10). Decides bubbles only; emotes and pose are never suppressed by it.</summary>
public static class ReactionSuppression
{
    public static bool SuppressBubble(bool quietTime, bool busy, bool presentation) =>
        quietTime || busy || presentation;
}

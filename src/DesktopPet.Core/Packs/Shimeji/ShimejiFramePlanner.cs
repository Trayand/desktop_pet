namespace DesktopPet.Core.Packs.Shimeji;

/// <summary>One strip: which pose fills each frame slot, and the single playback rate.</summary>
public sealed record FramePlan(IReadOnlyList<int> PoseIndexPerSlot, double Fps, bool TimingApproximated, int DroppedPoses);

/// <summary>
/// Turns per-pose durations into one fixed-rate strip (D-11). A pose that lasts longer fills more slots. When the slots
/// do not fit, the base tick is coarsened first; poses are only dropped when there are more poses than slots. Pure.
/// </summary>
public static class ShimejiFramePlanner
{
    /// <summary>
    /// Plans a strip of at most <see cref="PackLimits.MaxFramesPerAnimation"/> slots. Durations over
    /// <see cref="ShimejiConstants.MaxDurationTicks"/> are clamped. Callers validate first: an empty list, a duration
    /// below 1 or a tick length outside the accepted range is an argument error.
    /// </summary>
    public static FramePlan Plan(IReadOnlyList<int> durationTicks, int tickMs, bool restClass)
    {
        ArgumentNullException.ThrowIfNull(durationTicks);
        if (durationTicks.Count == 0)
            throw new ArgumentException("at least one pose duration is needed", nameof(durationTicks));
        if (durationTicks.Any(d => d < 1))
            throw new ArgumentException("pose durations must be at least 1 tick", nameof(durationTicks));
        if (tickMs is < ShimejiConstants.MinTickMs or > ShimejiConstants.MaxTickMs)
            throw new ArgumentOutOfRangeException(nameof(tickMs));

        var durations = durationTicks.Select(d => Math.Min(d, ShimejiConstants.MaxDurationTicks)).ToArray();
        var cap = restClass ? PackLimits.MaxRestFps : PackLimits.MaxFps;
        var capTicks = (long)cap * tickMs;
        var minBase = (int)((1000 + capTicks - 1) / capTicks);
        var start = Math.Max(durations.Aggregate(Gcd), minBase);

        // Every pose takes at least one slot, so with more poses than slots no base can fit.
        if (durations.Length <= PackLimits.MaxFramesPerAnimation)
        {
            // At base == largest duration each pose takes one slot, so this search always ends with a fit.
            var last = Math.Max(start, durations.Max());
            for (var tickBase = start; tickBase <= last; tickBase++)
            {
                if (durations.Sum(d => (long)Slots(d, tickBase)) > PackLimits.MaxFramesPerAnimation) continue;
                var slots = new List<int>();
                var approximated = false;
                for (var pose = 0; pose < durations.Length; pose++)
                {
                    var count = Slots(durations[pose], tickBase);
                    slots.AddRange(Enumerable.Repeat(pose, count));
                    approximated |= (long)count * tickBase != durationTicks[pose];
                }
                return new FramePlan(slots, 1000.0 / ((long)tickBase * tickMs), approximated, 0);
            }
        }

        return Sample(durations, tickMs, cap);
    }

    /// <summary>
    /// Fills every slot with the pose active at the middle of that slot's share of the total time. The rate follows
    /// from the share, so the cycle keeps its length unless the fps cap forces it to play slower.
    /// </summary>
    private static FramePlan Sample(int[] durations, int tickMs, int cap)
    {
        const int count = PackLimits.MaxFramesPerAnimation;
        var total = durations.Sum(d => (long)d);
        var slots = new int[count];
        var pose = 0;
        long end = durations[0];
        for (var k = 0; k < count; k++)
        {
            // (k + 0.5) * total / count < end, kept in whole numbers.
            while ((2L * k + 1) * total >= end * 2 * count) end += durations[++pose];
            slots[k] = pose;
        }
        var fps = Math.Min(cap, 1000.0 * count / ((double)total * tickMs));
        return new FramePlan(slots, fps, true, durations.Length - slots.Distinct().Count());
    }

    /// <summary>Duration divided by the base tick, rounded half away from zero, never below one slot.</summary>
    private static int Slots(int duration, int tickBase)
        => (int)Math.Max(1, (2L * duration + tickBase) / (2L * tickBase));

    private static int Gcd(int a, int b)
    {
        while (b != 0) (a, b) = (b, a % b);
        return a;
    }
}

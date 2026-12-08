namespace DesktopPet.Core;

public readonly record struct LoopInputs(
    bool Moving,
    TimeSpan? UntilFrameChange,
    TimeSpan? UntilBehaviourEnd,
    TimeSpan? UntilRevalidatePass,
    TimeSpan? UntilStruggleChange,
    bool DiagnosticsOn,
    bool SystemPaused,
    TimeSpan? UntilCursorPoll = null,
    TimeSpan? UntilInputCheck = null,
    TimeSpan? UntilNeedsSave = null,
    TimeSpan? UntilEffectEnd = null,
    TimeSpan? UntilIconPlay = null,
    TimeSpan? UntilPrankDue = null,
    TimeSpan? UntilClip = null,
    TimeSpan? UntilFidget = null,
    TimeSpan? UntilEmotionExpiry = null,
    TimeSpan? UntilReactionBoundary = null);

/// <summary>Single-slot timer decision for the whole pet (D-11, D-31, Pitfall 17).</summary>
public static class LoopPlanner
{
    public static TimeSpan? Decide(LoopInputs i)
    {
        if (i.SystemPaused) return null;
        if (i.Moving) return LoopScheduler.NextWait(LoopMode.Active, TimeSpan.Zero, i.DiagnosticsOn);

        TimeSpan? min = null;
        Take(ref min, i.UntilFrameChange);
        Take(ref min, i.UntilBehaviourEnd);
        Take(ref min, i.UntilRevalidatePass);
        Take(ref min, i.UntilStruggleChange);
        Take(ref min, i.UntilCursorPoll);
        Take(ref min, i.UntilInputCheck);
        Take(ref min, i.UntilNeedsSave);
        Take(ref min, i.UntilEffectEnd);
        Take(ref min, i.UntilIconPlay);
        Take(ref min, i.UntilPrankDue);
        Take(ref min, i.UntilClip);
        Take(ref min, i.UntilFidget);
        Take(ref min, i.UntilEmotionExpiry);
        Take(ref min, i.UntilReactionBoundary);

        return min is { } m
            ? LoopScheduler.NextWait(LoopMode.Idle, m, i.DiagnosticsOn)
            : LoopScheduler.NextWait(LoopMode.Paused, TimeSpan.Zero, i.DiagnosticsOn);
    }

    private static void Take(ref TimeSpan? min, TimeSpan? candidate)
    {
        if (candidate is not { } c) return;
        if (c < TimeSpan.Zero) c = TimeSpan.Zero;
        if (min is not { } m || c < m) min = c;
    }
}

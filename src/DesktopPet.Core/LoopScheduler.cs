namespace DesktopPet.Core;

public enum LoopMode { Active, Idle, Paused }

/// <summary>Pure decision for how long the loop thread sleeps next.</summary>
public static class LoopScheduler
{
    public static readonly TimeSpan ActiveInterval = TimeSpan.FromMilliseconds(16);
    // Only so the debug overlay can refresh; never used when diagnostics are off.
    private static readonly TimeSpan DiagnosticsCap = TimeSpan.FromMilliseconds(250);

    /// <returns>The wait until the next tick, or null to wait forever (zero wakeups).</returns>
    public static TimeSpan? NextWait(LoopMode mode, TimeSpan untilNextFrameChange, bool diagnosticsOn) => mode switch
    {
        LoopMode.Active => ActiveInterval,
        LoopMode.Idle => diagnosticsOn && untilNextFrameChange > DiagnosticsCap ? DiagnosticsCap : untilNextFrameChange,
        _ => diagnosticsOn ? DiagnosticsCap : null,
    };
}

namespace DesktopPet.Core.Prank;

/// <summary>
/// Lazy-environment wrapper over <see cref="PrankGate"/> (OVL-05): the environment factory (system queries)
/// is only invoked when the cheap checks pass, so an idle or blocked pet pays nothing.
/// </summary>
public static class PrankEvaluation
{
    public static PrankDecision Evaluate(PrankKind kind, PrankContext cheap, Func<PrankEnvironment> env) =>
        Evaluate(PrankGate.IsImplemented(kind), PrankVerification.IsVerified(kind), kind, cheap, env);

    internal static PrankDecision Evaluate(bool implemented, bool verified, PrankKind kind, PrankContext cheap,
        Func<PrankEnvironment> env)
    {
        var d = PrankGate.Evaluate(implemented, verified, kind, cheap);
        if (IsCheap(d.Reason)) return d;
        return PrankGate.Evaluate(implemented, verified, kind, cheap with { Env = env() });
    }

    public static string Status(PrankKind kind, PrankContext cheap, Func<PrankEnvironment> env) =>
        Status(PrankVerification.IsVerified(kind), kind, cheap, env);

    internal static string Status(bool verified, PrankKind kind, PrankContext cheap, Func<PrankEnvironment> env)
    {
        if (!verified) return PrankStatusLine.NotVerified;
        var d = PrankGate.Evaluate(true, true, kind, cheap);
        if (IsCheap(d.Reason)) return PrankStatusLine.For(d.Reason);
        return PrankStatusLine.Describe(kind, cheap with { Env = env() }, true);
    }

    private static bool IsCheap(PrankBlockReason r) => r is PrankBlockReason.NotImplemented
        or PrankBlockReason.PanicLatched or PrankBlockReason.PetHidden or PrankBlockReason.Paused
        or PrankBlockReason.SessionLocked or PrankBlockReason.FullscreenAnyMonitor or PrankBlockReason.ToggleOff;
}

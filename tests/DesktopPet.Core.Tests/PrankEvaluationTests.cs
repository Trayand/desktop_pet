using DesktopPet.Core.Prank;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PrankEvaluationTests
{
    private static PrankEnvironment Clear => new(true, true, true, TimeSpan.FromSeconds(30), true, IconShellState.Ready);

    private static PrankContext Ctx(HideReason h = HideReason.None, bool paused = false, bool locked = false,
        bool fs = false, bool on = true) => new(h, paused, locked, fs, on);

    [Theory]
    [InlineData(HideReason.Panic, false, false, false, true)]
    [InlineData(HideReason.UserHide, false, false, false, true)]
    [InlineData(HideReason.None, true, false, false, true)]
    [InlineData(HideReason.None, false, true, false, true)]
    [InlineData(HideReason.None, false, false, true, true)]
    [InlineData(HideReason.None, false, false, false, false)]
    public void Cheap_denial_does_not_invoke_factory(HideReason h, bool p, bool l, bool f, bool on)
    {
        int calls = 0;
        var cheap = Ctx(h, p, l, f, on);
        var d = PrankEvaluation.Evaluate(true, true, PrankKind.Icons, cheap, () => { calls++; return Clear; });
        Assert.Equal(0, calls);
        Assert.Equal(PrankGate.Evaluate(true, true, PrankKind.Icons, cheap), d);
    }

    [Fact]
    public void Not_implemented_does_not_invoke_factory()
    {
        int calls = 0;
        var d = PrankEvaluation.Evaluate(false, true, PrankKind.Icons, Ctx(), () => { calls++; return Clear; });
        Assert.Equal(0, calls);
        Assert.Equal(PrankBlockReason.NotImplemented, d.Reason);
    }

    [Fact]
    public void Passing_cheap_invokes_factory_exactly_once()
    {
        int calls = 0;
        var d = PrankEvaluation.Evaluate(true, true, PrankKind.Cursor, Ctx(), () => { calls++; return Clear; });
        Assert.Equal(1, calls);
        Assert.True(d.Allowed);
    }

    [Fact]
    public void Unverified_with_cheap_pass_reports_after_env()
    {
        int calls = 0;
        var d = PrankEvaluation.Evaluate(true, false, PrankKind.Icons, Ctx(), () => { calls++; return Clear; });
        Assert.Equal(1, calls);
        Assert.Equal(PrankBlockReason.KindNotVerified, d.Reason);
    }

    [Fact]
    public void Public_evaluate_with_repo_constants_allows_only_when_acknowledged_and_all_clear()
    {
        // Owner decision 2026-12-11: the verified constants are true, so the remaining gates decide.
        foreach (var k in Enum.GetValues<PrankKind>())
        {
            Assert.True(PrankEvaluation.Evaluate(k, Ctx(), () => Clear).Allowed);
            Assert.Equal(PrankBlockReason.NotAcknowledged,
                PrankEvaluation.Evaluate(k, Ctx(), () => Clear with { Acknowledged = false }).Reason);
            Assert.Equal(PrankBlockReason.PanicLatched, PrankEvaluation.Evaluate(k, Ctx(HideReason.Panic), () => Clear).Reason);
            Assert.Equal(PrankBlockReason.FullscreenAnyMonitor, PrankEvaluation.Evaluate(k, Ctx(fs: true), () => Clear).Reason);
            Assert.Equal(PrankBlockReason.UserActive,
                PrankEvaluation.Evaluate(k, Ctx(), () => Clear with { UserIdle = TimeSpan.Zero }).Reason);
        }
    }

    [Fact]
    public void Property_equals_full_gate_over_500_seeds()
    {
        var rng = new Random(1234);
        var kinds = Enum.GetValues<PrankKind>();
        var hides = new[] { HideReason.None, HideReason.UserHide, HideReason.Panic };
        for (int i = 0; i < 500; i++)
        {
            var kind = kinds[rng.Next(kinds.Length)];
            bool verified = rng.Next(2) == 0;
            bool impl = rng.Next(4) != 0;
            var cheap = Ctx(hides[rng.Next(3)], rng.Next(5) == 0, rng.Next(5) == 0, rng.Next(5) == 0, rng.Next(4) != 0);
            var env = new PrankEnvironment(rng.Next(4) != 0, rng.Next(4) != 0, rng.Next(4) != 0,
                TimeSpan.FromSeconds(rng.Next(0, 30)), rng.Next(4) != 0, (IconShellState)rng.Next(5));
            var actual = PrankEvaluation.Evaluate(impl, verified, kind, cheap, () => env);
            Assert.Equal(PrankGate.Evaluate(impl, verified, kind, cheap with { Env = env }), actual);
        }
    }

    [Fact]
    public void Status_unverified_does_not_invoke_factory()
    {
        int calls = 0;
        var s = PrankEvaluation.Status(false, PrankKind.Icons, Ctx(), () => { calls++; return Clear; });
        Assert.Equal(0, calls);
        Assert.Equal(PrankStatusLine.NotVerified, s);
    }

    [Fact]
    public void Status_cheap_denial_is_lazy_and_matches_describe()
    {
        int calls = 0;
        var cheap = Ctx(paused: true);
        var s = PrankEvaluation.Status(true, PrankKind.Icons, cheap, () => { calls++; return Clear; });
        Assert.Equal(0, calls);
        Assert.Equal(PrankStatusLine.Describe(PrankKind.Icons, cheap, true), s);
    }

    [Fact]
    public void Status_equals_describe_of_full_context_over_seeds()
    {
        var rng = new Random(99);
        for (int i = 0; i < 200; i++)
        {
            var kind = (PrankKind)rng.Next(3);
            var cheap = Ctx(HideReason.None, rng.Next(6) == 0, false, false, rng.Next(4) != 0);
            var env = new PrankEnvironment(rng.Next(4) != 0, rng.Next(4) != 0, rng.Next(4) != 0,
                TimeSpan.FromSeconds(rng.Next(0, 30)), rng.Next(4) != 0, (IconShellState)rng.Next(5));
            Assert.Equal(PrankStatusLine.Describe(kind, cheap with { Env = env }, true),
                PrankEvaluation.Status(true, kind, cheap, () => env));
        }
    }

    [Fact]
    public void Public_status_follows_the_live_gate_with_repo_constants()
    {
        // Owner decision 2026-12-11: verified constants are true, so the unverified sentence is no longer shown.
        Assert.Equal(PrankStatusLine.On, PrankEvaluation.Status(PrankKind.Icons, Ctx(), () => Clear));
        Assert.Equal(PrankStatusLine.NotAcknowledged,
            PrankEvaluation.Status(PrankKind.Icons, Ctx(), () => Clear with { Acknowledged = false }));
    }
}

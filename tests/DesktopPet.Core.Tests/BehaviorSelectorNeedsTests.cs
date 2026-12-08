using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class BehaviorSelectorNeedsTests
{
    [Fact]
    public void Neutral_has_no_weights_and_unit_multipliers()
    {
        var b = NeedsBias.Neutral;
        b.EatWeight.ShouldBe(0); b.GoHomeWeight.ShouldBe(0);
        new[] { b.SleepMultiplier, b.SitMultiplier, b.WalkMultiplier, b.RunMultiplier, b.JumpMultiplier, b.ChaseMultiplier, b.LookMultiplier }
            .ShouldAllBe(m => m == 1);
    }

    [Fact]
    public void Very_hungry_with_food_gets_eat_40()
    {
        var b = NeedsBias.From(new Needs(30, 70, 70), false, true, true);
        b.EatWeight.ShouldBe(40); b.SleepMultiplier.ShouldBe(1); b.GoHomeWeight.ShouldBe(0);
    }

    [Fact]
    public void Eat_weight_base_and_cutoff()
    {
        NeedsBias.From(new Needs(60, 70, 70), false, true, true).EatWeight.ShouldBe(25);
        NeedsBias.From(new Needs(90, 70, 70), false, true, true).EatWeight.ShouldBe(0);
    }

    [Fact]
    public void No_food_means_no_eat_and_quiet_sadness()
    {
        var b = NeedsBias.From(new Needs(30, 70, 70), false, false, true);
        b.EatWeight.ShouldBe(0); b.SitMultiplier.ShouldBe(1.5);
    }

    [Fact]
    public void Tired_sleeps_more_and_very_tired_goes_home_when_reachable()
    {
        var t = NeedsBias.From(new Needs(70, 30, 70), false, true, true);
        t.SleepMultiplier.ShouldBe(4); t.GoHomeWeight.ShouldBe(0);
        NeedsBias.From(new Needs(70, 20, 70), false, true, true).GoHomeWeight.ShouldBe(100);
        NeedsBias.From(new Needs(70, 20, 70), false, true, false).GoHomeWeight.ShouldBe(0);
    }

    [Fact]
    public void Sad_doubles_chase_and_look()
    {
        var b = NeedsBias.From(new Needs(70, 70, 20), false, true, true);
        b.ChaseMultiplier.ShouldBe(2); b.LookMultiplier.ShouldBe(2);
    }

    [Fact]
    public void Napping_quiets_movement()
    {
        var b = NeedsBias.From(new Needs(70, 70, 70), true, true, true);
        b.WalkMultiplier.ShouldBe(0.5); b.RunMultiplier.ShouldBe(0); b.JumpMultiplier.ShouldBe(0);
        b.ChaseMultiplier.ShouldBe(0); b.SitMultiplier.ShouldBe(2); b.SleepMultiplier.ShouldBeGreaterThanOrEqualTo(2);
    }

    // ---- selector (Task 2) ----

    private static readonly ApproachHint FoodHint = new(true, 1, 100);

    private static SelectionContext Full(NeedsBias? bias, bool sleep = true) => new(
        1000, 1000, 1, 100, sleep, null, ReachDirection: 1, ReachApproachArt: 50, Bias: bias,
        Food: FoodHint, Home: new ApproachHint(true, -1, 200), Chase: new ApproachHint(true, 1, 150), LookDirection: -1);

    private static SelectionContext Pinned(NeedsBias? bias) => new(1000, 1000, 0, 0, false, null, Bias: bias, Food: FoodHint);

    private static Dictionary<Behavior, int> Draw(SelectionContext ctx, int seed, int n = 4000)
    {
        var s = new BehaviorSelector(new Random(seed));
        var d = new Dictionary<Behavior, int>();
        for (var i = 0; i < n; i++) { var k = s.Next(ctx).Kind; d[k] = d.GetValueOrDefault(k) + 1; }
        return d;
    }

    [Fact]
    public void Capacity_matches_enum()
        => BehaviorSelector.CandidateCapacity.ShouldBe(Enum.GetValues<Behavior>().Length);

    [Fact]
    public void All_twelve_kinds_selectable()
    {
        var bias = NeedsBias.Neutral with { EatWeight = 25, GoHomeWeight = 20 };
        var d = Draw(Full(bias) with { Play = new ApproachHint(true, 1, 120) }, 99);
        Enum.GetValues<Behavior>().Length.ShouldBe(13); // Phase 7 appended IconPlay
        foreach (var b in Enum.GetValues<Behavior>()) d.GetValueOrDefault(b).ShouldBeGreaterThan(0, b.ToString());
    }

    [Fact]
    public void Napping_never_runs_jumps_or_chases()
    {
        var bias = NeedsBias.From(new Needs(70, 70, 70), true, true, true);
        var d = Draw(Full(bias), 5);
        d.GetValueOrDefault(Behavior.Run).ShouldBe(0);
        d.GetValueOrDefault(Behavior.Jump).ShouldBe(0);
        d.GetValueOrDefault(Behavior.Chase).ShouldBe(0);
    }

    [Fact]
    public void Plans_carry_hint_data()
    {
        var s = new BehaviorSelector(new Random(3));
        SelectionContext Only(Behavior b) => b switch
        {
            Behavior.Eat => new(1000, 1000, 0, 0, false, Behavior.Idle, Bias: NeedsBias.Neutral with { EatWeight = 1e9 }, Food: new(true, -1, 77, true)),
            Behavior.GoHome => new(1000, 1000, 0, 0, false, Behavior.Idle, Bias: NeedsBias.Neutral with { GoHomeWeight = 1e9 }, Home: new(true, 1, 88, true)),
            Behavior.Chase => new(1000, 1000, 0, 0, false, Behavior.Idle, Bias: NeedsBias.Neutral with { ChaseMultiplier = 1e9 }, Chase: new(true, -1, 99)),
            _ => new(1000, 1000, 0, 0, false, Behavior.Idle, Bias: NeedsBias.Neutral with { LookMultiplier = 1e9 }, LookDirection: -1),
        };
        var eat = s.Next(Only(Behavior.Eat));
        eat.Kind.ShouldBe(Behavior.Eat); eat.Direction.ShouldBe(-1); eat.DistanceArt.ShouldBe(77); eat.ViaReach.ShouldBeTrue();
        eat.Duration.TotalSeconds.ShouldBeInRange(5.5, 6.5);
        var home = s.Next(Only(Behavior.GoHome));
        home.Kind.ShouldBe(Behavior.GoHome); home.Direction.ShouldBe(1); home.DistanceArt.ShouldBe(88);
        home.Duration.ShouldBe(TimeSpan.Zero); home.ViaReach.ShouldBeTrue();
        var chase = s.Next(Only(Behavior.Chase));
        chase.Kind.ShouldBe(Behavior.Chase); chase.Direction.ShouldBe(-1); chase.DistanceArt.ShouldBe(99);
        chase.Duration.TotalSeconds.ShouldBe(CursorFollow.ChaseMaxSeconds);
        var look = s.Next(Only(Behavior.Look));
        look.Kind.ShouldBe(Behavior.Look); look.Direction.ShouldBe(-1);
        look.Duration.TotalSeconds.ShouldBeInRange(1.5, 3);
    }

    [Fact]
    public void Hungry_with_food_eats_at_expected_share()
    {
        var hungry = NeedsBias.From(new Needs(30, 70, 70), false, true, false);
        hungry.EatWeight.ShouldBe(40);
        var d = Draw(Pinned(hungry), 11);
        // Pinned base weights: Idle 30 + Walk 30 + Run 10 + Sit 12 + Jump 10 = 92 (no sleep, climb, reach, chase, look, home).
        const double others = BehaviorSelector.WeightIdle + BehaviorSelector.WeightWalk + BehaviorSelector.WeightRun
            + BehaviorSelector.WeightSit + BehaviorSelector.WeightJump;
        var expected = 40.0 / (40 + others);
        var share = d.GetValueOrDefault(Behavior.Eat) / 4000.0;
        share.ShouldBeGreaterThan(0.25);
        share.ShouldBe(expected, 0.03);
        Draw(Pinned(NeedsBias.Neutral), 11).GetValueOrDefault(Behavior.Eat).ShouldBe(0);
    }

    [Fact]
    public void Tired_picks_sleep_much_more_often()
    {
        var tired = NeedsBias.From(new Needs(70, 30, 70), false, false, false);
        SelectionContext C(NeedsBias b) => new(1000, 1000, 0, 0, true, null, Bias: b);
        var a = Draw(C(tired), 21).GetValueOrDefault(Behavior.Sleep);
        var n = Draw(C(NeedsBias.Neutral), 21).GetValueOrDefault(Behavior.Sleep);
        a.ShouldBeGreaterThan((int)(n * 2.5));
    }

    [Fact]
    public void Very_tired_with_home_picks_go_home_often()
    {
        var b = NeedsBias.From(new Needs(70, 20, 70), false, false, true);
        var ctx = new SelectionContext(1000, 1000, 0, 0, true, null, Bias: b, Home: new(true, 1, 200));
        Draw(ctx, 8).GetValueOrDefault(Behavior.GoHome).ShouldBeGreaterThan(1000);
    }
}

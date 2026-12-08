using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Plan 10-01 unit table for DodgePolicy: every flag, cornered, scale, cooldown, hourly cap, roll-last, direction.</summary>
public class DodgePolicyTests
{
    private sealed class FixedRandom(double value) : Random
    {
        public int Calls;
        public override double NextDouble() { Calls++; return value; }
        protected override double Sample() { Calls++; return value; }
    }

    private static readonly DodgeEligibility Ok = new(
        Grounded: true, PhaseAllowsDodge: true, Chasing: false, PressedOrDragging: false, PrankBusy: false,
        PanicLatched: false, Fullscreen: false, Hidden: false, Paused: false, Away: false,
        NappingOrSleepingOrEating: false, IconHold: false, Gliding: false, Frozen: false, AlreadyDodging: false);

    private static DodgeEligibility Break(int i) => i switch
    {
        0 => Ok with { Grounded = false },
        1 => Ok with { PhaseAllowsDodge = false },
        2 => Ok with { Chasing = true },
        3 => Ok with { PressedOrDragging = true },
        4 => Ok with { PrankBusy = true },
        5 => Ok with { PanicLatched = true },
        6 => Ok with { Fullscreen = true },
        7 => Ok with { Hidden = true },
        8 => Ok with { Paused = true },
        9 => Ok with { Away = true },
        10 => Ok with { NappingOrSleepingOrEating = true },
        11 => Ok with { IconHold = true },
        12 => Ok with { Gliding = true },
        13 => Ok with { Frozen = true },
        14 => Ok with { AlreadyDodging = true },
        _ => throw new ArgumentOutOfRangeException(nameof(i)),
    };

    private static readonly TimeSpan T0 = TimeSpan.FromMinutes(10);

    private static DodgeDecision Go(DodgePolicy p, TimeSpan now, Random rng,
        bool enabled = true, ActivityLevel level = ActivityLevel.Normal,
        DodgeEligibility? press = null, DodgeEligibility? live = null,
        double left = 500, double right = 500, double scale = 1.0, bool cursorLeft = true) =>
        p.Decide(now, enabled, level, press ?? Ok, live ?? Ok, left, right, scale, cursorLeft, rng);

    public static IEnumerable<object[]> FlagRows() => Enumerable.Range(0, 15).Select(i => new object[] { i });

    [Fact]
    public void Baseline_all_clear_with_low_roll_dodges()
    {
        Go(new DodgePolicy(), T0, new FixedRandom(0.0)).Dodge.ShouldBeTrue();
    }

    [Fact]
    public void Ok_eligibility_is_not_blocked() => Ok.Blocked.ShouldBeFalse();

    [Theory]
    [MemberData(nameof(FlagRows))]
    public void Each_flag_blocks_at_press(int flag)
    {
        Break(flag).Blocked.ShouldBeTrue();
        var rng = new FixedRandom(0.0);
        Go(new DodgePolicy(), T0, rng, press: Break(flag)).Dodge.ShouldBeFalse();
        rng.Calls.ShouldBe(0);
    }

    [Theory]
    [MemberData(nameof(FlagRows))]
    public void Each_flag_blocks_live(int flag)
    {
        var rng = new FixedRandom(0.0);
        Go(new DodgePolicy(), T0, rng, live: Break(flag)).Dodge.ShouldBeFalse();
        rng.Calls.ShouldBe(0);
    }

    [Fact]
    public void Disabled_flag_never_dodges()
    {
        var rng = new FixedRandom(0.0);
        Go(new DodgePolicy(), T0, rng, enabled: false).Dodge.ShouldBeFalse();
        rng.Calls.ShouldBe(0);
    }

    [Fact]
    public void Calm_never_dodges()
    {
        var rng = new FixedRandom(0.0);
        Go(new DodgePolicy(), T0, rng, level: ActivityLevel.Calm).Dodge.ShouldBeFalse();
        rng.Calls.ShouldBe(0);
    }

    [Fact]
    public void Chance_table()
    {
        DodgeTuning.ChanceFor(ActivityLevel.Calm).ShouldBe(0.0);
        DodgeTuning.ChanceFor(ActivityLevel.Normal).ShouldBe(1.0 / 3.0, 1e-12);
        DodgeTuning.ChanceFor(ActivityLevel.Chaotic).ShouldBe(0.5, 1e-12);
        DodgeTuning.Cooldown.ShouldBe(TimeSpan.FromMinutes(5));
        DodgeTuning.HourlyCap.ShouldBe(4);
        DodgeTuning.MinDodgeRunArt.ShouldBe(260.0);
        DodgeTuning.RunSeconds.ShouldBe(2.0);
    }

    [Theory]
    [InlineData(ActivityLevel.Normal, 0.32, true)]
    [InlineData(ActivityLevel.Normal, 0.34, false)]
    [InlineData(ActivityLevel.Chaotic, 0.49, true)]
    [InlineData(ActivityLevel.Chaotic, 0.51, false)]
    public void Roll_threshold(ActivityLevel level, double roll, bool expected)
    {
        Go(new DodgePolicy(), T0, new FixedRandom(roll), level: level).Dodge.ShouldBe(expected);
    }

    [Fact]
    public void Cooldown_boundary()
    {
        var p = new DodgePolicy();
        p.Commit(T0);
        Go(p, T0 + TimeSpan.FromMinutes(1), new FixedRandom(0.0)).Dodge.ShouldBeFalse(); // consumes JustDodged
        Go(p, T0 + new TimeSpan(0, 4, 59), new FixedRandom(0.0)).Dodge.ShouldBeFalse();
        Go(p, T0 + new TimeSpan(0, 5, 0), new FixedRandom(0.0)).Dodge.ShouldBeTrue();
    }

    [Fact]
    public void Cooldown_blocks_without_consuming_randomness()
    {
        var p = new DodgePolicy();
        p.Commit(T0);
        Go(p, T0 + TimeSpan.FromSeconds(1), new FixedRandom(0.0)); // JustDodged
        var rng = new FixedRandom(0.0);
        Go(p, T0 + new TimeSpan(0, 4, 59), rng).Dodge.ShouldBeFalse();
        rng.Calls.ShouldBe(0);
    }

    [Fact]
    public void Plain_click_after_commit_is_forced_even_when_cooldown_expired()
    {
        var p = new DodgePolicy();
        p.Commit(T0);
        var rng = new FixedRandom(0.0);
        Go(p, T0 + TimeSpan.FromMinutes(30), rng).Dodge.ShouldBeFalse(); // G-B
        rng.Calls.ShouldBe(0);
        Go(p, T0 + TimeSpan.FromMinutes(31), new FixedRandom(0.0)).Dodge.ShouldBeTrue(); // flag was cleared
    }

    [Fact]
    public void Decide_does_not_mutate_state()
    {
        var p = new DodgePolicy();
        Go(p, T0, new FixedRandom(0.0)).Dodge.ShouldBeTrue();
        Go(p, T0, new FixedRandom(0.0)).Dodge.ShouldBeTrue(); // no Commit: still allowed
    }

    [Fact]
    public void Fifth_dodge_inside_one_hour_is_blocked_then_allowed_when_oldest_is_60_min_old()
    {
        var p = new DodgePolicy();
        for (int i = 0; i < 4; i++)
        {
            var t = T0 + TimeSpan.FromMinutes(i * 6);
            Go(p, t - TimeSpan.FromSeconds(0), new FixedRandom(0.0)).Dodge.ShouldBeTrue();
            p.Commit(t);
            Go(p, t + TimeSpan.FromSeconds(1), new FixedRandom(0.0)).Dodge.ShouldBeFalse(); // consume JustDodged
        }
        var rng = new FixedRandom(0.0);
        Go(p, T0 + TimeSpan.FromMinutes(30), rng).Dodge.ShouldBeFalse();
        rng.Calls.ShouldBe(0);
        Go(p, T0 + new TimeSpan(0, 59, 59), new FixedRandom(0.0)).Dodge.ShouldBeFalse();
        Go(p, T0 + TimeSpan.FromMinutes(60), new FixedRandom(0.0)).Dodge.ShouldBeTrue();
    }

    [Fact]
    public void Guard_failures_leave_the_seeded_random_untouched()
    {
        var guards = new List<Action<DodgePolicy, Random>>
        {
            (p, r) => Go(p, T0, r, enabled: false),
            (p, r) => Go(p, T0, r, level: ActivityLevel.Calm),
            (p, r) => Go(p, T0, r, press: Break(2)),
            (p, r) => Go(p, T0, r, live: Break(5)),
            (p, r) => Go(p, T0, r, left: 10, right: 10),
            (p, r) => Go(p, T0, r, scale: double.NaN),
            (p, r) => Go(p, T0, r, left: double.PositiveInfinity),
        };
        foreach (var g in guards)
        {
            var used = new Random(1234);
            g(new DodgePolicy(), used);
            used.NextDouble().ShouldBe(new Random(1234).NextDouble());
        }
    }

    [Fact]
    public void Cornered_at_scale_1()
    {
        var rng = new FixedRandom(0.0);
        Go(new DodgePolicy(), T0, rng, left: 259, right: 259).Dodge.ShouldBeFalse();
        rng.Calls.ShouldBe(0);
        var d = Go(new DodgePolicy(), T0, new FixedRandom(0.0), left: 259, right: 260, cursorLeft: false);
        d.Dodge.ShouldBeTrue();
        d.Direction.ShouldBe(+1);
        var d2 = Go(new DodgePolicy(), T0, new FixedRandom(0.0), left: 260, right: 100, cursorLeft: true);
        d2.Dodge.ShouldBeTrue();
        d2.Direction.ShouldBe(-1);
    }

    [Theory]
    [InlineData(1.0, 300.0, true)]
    [InlineData(1.15, 300.0, true)]   // 260 * 1.15 = 299
    [InlineData(1.5, 300.0, false)]   // 390
    [InlineData(2.0, 300.0, false)]   // 520
    [InlineData(2.0, 520.0, true)]
    [InlineData(1.5, 389.0, false)]
    [InlineData(1.5, 390.0, true)]
    public void Scale_threshold(double scale, double free, bool expected)
    {
        Go(new DodgePolicy(), T0, new FixedRandom(0.0), left: free, right: free, scale: scale).Dodge.ShouldBe(expected);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-1.0)]
    [InlineData(0.0)]
    public void Bad_scale_never_dodges(double scale)
    {
        Go(new DodgePolicy(), T0, new FixedRandom(0.0), scale: scale).Dodge.ShouldBeFalse();
    }

    [Theory]
    [InlineData(double.NaN, 500.0)]
    [InlineData(500.0, double.NaN)]
    [InlineData(double.PositiveInfinity, 500.0)]
    [InlineData(500.0, double.NegativeInfinity)]
    public void Non_finite_free_run_never_dodges(double l, double r)
    {
        Go(new DodgePolicy(), T0, new FixedRandom(0.0), left: l, right: r).Dodge.ShouldBeFalse();
    }

    [Theory]
    [InlineData(true, 500.0, 500.0, +1)]   // cursor left of pet -> run right
    [InlineData(false, 500.0, 500.0, -1)]  // cursor right of pet -> run left
    [InlineData(true, 500.0, 100.0, -1)]   // away side (right) has no room -> left
    [InlineData(false, 100.0, 500.0, +1)]  // away side (left) has no room -> right
    public void Direction_is_away_from_cursor_when_room_else_other_side(bool cursorLeft, double l, double r, int expected)
    {
        var d = Go(new DodgePolicy(), T0, new FixedRandom(0.0), left: l, right: r, cursorLeft: cursorLeft);
        d.Dodge.ShouldBeTrue();
        d.Direction.ShouldBe(expected);
    }

    [Fact]
    public void No_dodge_has_direction_zero() => Go(new DodgePolicy(), T0, new FixedRandom(0.9)).Direction.ShouldBe(0);
}

using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Playful;
using DesktopPet.Core.Tests.Support;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// D-18 / D-30 wake budget (plan 09-12). A 10-minute fake-clock run of the resting pet through the shared
/// <see cref="RestingWakeScenario"/> (restOnly PetAgent, the Phase 8 default-branch LoopInputs shape), with the three Phase 9
/// deadlines added exactly as the controller's default branch adds them: UntilClip and UntilFidget from a BlendDirector,
/// UntilEmotionExpiry from an ExpressionState, and the idle frame deadline recomputed for a 4 fps idle strip (8 fps while a
/// Happy variant plays). D-22: roaming is informational only; nothing here asserts roaming wake counts.
/// This is the authoritative idle-cost gate until a visible-pet CPU run exists (D-30); it never stands in for one.
/// </summary>
public class LoopWakeBudgetTests
{
    private const double Seconds = RestingWakeScenario.Seconds; // 600
    private const double IdleFramePeriod = 0.25;                // 4 fps idle strip
    private const double VariantFramePeriod = 0.125;            // 8 fps Happy variant strip

    private static LoadedPack Pack()
    {
        var strips = new Dictionary<string, int>
        {
            ["idle"] = 4, ["walk"] = 4, ["held"] = 1, ["sit"] = 4, ["sleep"] = 4, ["nap"] = 4,
            ["fidget_look"] = 4, ["fidget_yawn"] = 8, ["fidget_stretch"] = 24,
        };
        var anims = strips.ToDictionary(k => k.Key, k => new AnimationDef(k.Key + ".png", 8));
        return new LoadedPack("dir", "p", new PackManifest(2, 64, 64, anims), false, strips);
    }

    /// <summary>Everything off: the director and the expression state are disabled, so every new deadline is null (D-03).</summary>
    private static Func<PetAgent, double, LoopInputs, LoopInputs> DisabledHook()
    {
        var expr = new ExpressionState(new Random(5));
        var blend = new BlendDirector(new Random(6));
        var pack = Pack();
        return (agent, now, inputs) =>
        {
            var v = agent.View;
            blend.Update(agent.Now, new BlendView(v.Anim, v.FacingLeft, v.Moving, false, v.AnimStart), pack, expr, null).ShouldBeNull();
            return inputs with
            {
                UntilClip = blend.UntilClip(agent.Now),
                UntilFidget = blend.UntilFidget(agent.Now),
                UntilEmotionExpiry = expr.UntilEmotionExpiry(TimeSpan.FromSeconds(now)),
            };
        };
    }

    /// <summary>
    /// Expressive resting: emotion changes injected (a Sleepy stretch and Petted events), director enabled with fidget art,
    /// idle frame deadline at 4 fps (8 fps while Happy), the same inputs the controller's default branch builds.
    /// </summary>
    private static Func<PetAgent, double, LoopInputs, LoopInputs> ExpressiveHook(bool sleepyAndPetted = true, bool on = true)
    {
        var expr = new ExpressionState(new Random(5));
        expr.SetEnabled(on);
        var blend = new BlendDirector(new Random(6));
        blend.SetEnabled(on);
        var pack = Pack();
        var activity = ActivityProfile.For(ActivityLevel.Normal);
        double[] pets = { 150, 151.5, 300, 420, 421, 540 };
        var nextPet = 0;
        return (agent, now, inputs) =>
        {
            var t = TimeSpan.FromSeconds(now);
            var sleepy = sleepyAndPetted && now >= 60 && now < 200;
            if (sleepyAndPetted && nextPet < pets.Length && now >= pets[nextPet]) { expr.NotePetted(); nextPet++; }
            expr.Step(new Needs(70, sleepy ? 20 : 70, 70), false, t);
            agent.ExpressiveEnabled = on;
            agent.SetBias(expr.Bias(NeedsBias.Neutral, activity));
            agent.SetDurationScale(expr.IdleScale(activity));

            var v = agent.View;
            var resting = agent.Phase == AgentPhase.Resting && v.Anim == "idle" && !v.Moving && agent.Activity == PetActivity.None;
            var frame = blend.Update(agent.Now, new BlendView(v.Anim, v.FacingLeft, v.Moving, resting, v.AnimStart), pack, expr, null);

            TimeSpan? untilFrame = null;
            if (!v.Moving && frame is null)
            {
                // Only the idle strip has an 8 fps Happy variant; sit and sleep strips stay at 4 fps.
                var period = v.Anim == "idle" && expr.Current == Emotion.Happy ? VariantFramePeriod : IdleFramePeriod;
                var elapsed = Math.Max(0, now - v.AnimStart.TotalSeconds);
                var remaining = period - (elapsed % period);
                // A real timer never fires before its deadline. The shared Phase 8 scenario lets float rounding produce a
                // second, sub-millisecond wake at each frame boundary (about half of the 3285 baseline wakes); that is kept
                // as is for the OFF literal, but not reproduced for the expressive run, which models the boundary as passed.
                if (remaining < 0.001) remaining += period;
                untilFrame = TimeSpan.FromSeconds(remaining);
            }
            return inputs with
            {
                UntilFrameChange = untilFrame,
                UntilClip = blend.UntilClip(agent.Now),
                UntilFidget = blend.UntilFidget(agent.Now),
                UntilEmotionExpiry = expr.UntilEmotionExpiry(t),
            };
        };
    }

    [Fact]
    public void Resting_expressive_wakes_at_most_8_per_second_and_at_most_2x_the_phase8_baseline()
    {
        var wakes = RestingWakeScenario.CountWakes(ExpressiveHook());
        (wakes / Seconds).ShouldBeLessThanOrEqualTo(8.0, $"{wakes} wakes in {Seconds} s");
        wakes.ShouldBeLessThanOrEqualTo(2 * LoopWakeBaselineTests.Phase8RestingWakes, $"{wakes} wakes vs 2x baseline");
    }

    [Fact]
    public void Expressive_run_is_deterministic()
        => RestingWakeScenario.CountWakes(ExpressiveHook()).ShouldBe(RestingWakeScenario.CountWakes(ExpressiveHook()));

    [Fact]
    public void Expressive_off_equals_the_phase8_baseline_literal_exactly()
    {
        RestingWakeScenario.CountWakes(DisabledHook()).ShouldBe(LoopWakeBaselineTests.Phase8RestingWakes);
        RestingWakeScenario.CountWakes().ShouldBe(LoopWakeBaselineTests.Phase8RestingWakes);
    }

    [Fact]
    public void Disabled_count_does_not_exceed_the_expressive_count()
    {
        // Like for like: the same 4 fps frame model and the same injected events, with the Expressive switch off or on.
        var off = RestingWakeScenario.CountWakes(ExpressiveHook(on: false));
        var on = RestingWakeScenario.CountWakes(ExpressiveHook(on: true));
        off.ShouldBeLessThanOrEqualTo(on);
    }

    [Fact]
    public void Expressive_without_injected_emotions_stays_within_the_same_budget()
    {
        var wakes = RestingWakeScenario.CountWakes(ExpressiveHook(sleepyAndPetted: false));
        (wakes / Seconds).ShouldBeLessThanOrEqualTo(8.0);
        wakes.ShouldBeLessThanOrEqualTo(2 * LoopWakeBaselineTests.Phase8RestingWakes);
    }

    [Fact]
    public void Napping_has_no_wakes_after_the_first_settle_in_both_modes()
    {
        // A napping pet shows a held single nap pose and has no behaviour end: the controller schedules nothing but the
        // pass/frame deadlines, which this scenario drops (D-05, D-16). The new deadlines must add none.
        Func<Func<PetAgent, double, LoopInputs, LoopInputs>, Func<PetAgent, double, LoopInputs, LoopInputs>> napOnly =
            inner => (agent, now, inputs) =>
                inner(agent, now, inputs with { UntilFrameChange = null, UntilRevalidatePass = null }) with { UntilFrameChange = null };

        var off = RestingWakeScenario.CountWakes(napOnly(DisabledHook()), a => a.BeginNap());
        var on = RestingWakeScenario.CountWakes(napOnly(ExpressiveHook(sleepyAndPetted: false)), a => a.BeginNap());
        off.ShouldBeLessThanOrEqualTo(1);
        on.ShouldBeLessThanOrEqualTo(1);
    }

    // ---- 10-11: the time-of-day boundary deadline (D-20). Fake wall clock and fake monotonic clock; nothing sleeps.

    private static readonly ReactionSettings TimeOn = new(true, false, false);
    private static readonly ReactionGates Open = default;
    private static readonly ReactionGates Closed = default(ReactionGates) with { Fullscreen = true };

    private static TimeZoneInfo Pacific()
    {
        foreach (var id in new[] { "Pacific Standard Time", "America/Los_Angeles" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (TimeZoneNotFoundException) { }
        }
        throw new InvalidOperationException("no Pacific zone on this machine");
    }

    /// <summary>One simulated wake loop over a ReactionCoordinator: wait the computed deadline, poll, count.</summary>
    private sealed class BoundaryLoop
    {
        public readonly ReactionCoordinator Coord;
        public readonly TimeZoneInfo Zone;
        public DateTimeOffset Wall;
        public TimeSpan Mono;
        public int Wakes;
        public readonly List<ReactionPlan> Plans = new();
        public ReactionSettings Settings = TimeOn;
        public ReactionGates Gates = Open;
        public bool Hidden, Paused;

        public BoundaryLoop(DateTimeOffset start, TimeZoneInfo zone)
        {
            Zone = zone; Wall = start;
            Coord = new ReactionCoordinator(start, zone);
        }

        public TimeSpan? Until() => Coord.UntilReactionBoundary(Wall, Settings, Hidden, Paused);

        /// <summary>One wake: advance both clocks by the deadline, poll, and assert the new deadline is positive.</summary>
        public bool Step(DateTimeOffset end)
        {
            if (Until() is not { } wait) return false;
            wait.ShouldBeGreaterThan(TimeSpan.Zero, "a wait computed after a poll must never be zero or negative");
            if (Wall + wait > end) return false;
            Advance(wait);
            return true;
        }

        public void Advance(TimeSpan by)
        {
            Wall += by; Mono += by; Wakes++;
            if (Coord.PollTime(Wall, Mono, Settings, Gates) is { } p) Plans.Add(p);
            if (Until() is { } next) next.ShouldBeGreaterThan(TimeSpan.Zero, "spin hazard: deadline at or below zero after a poll");
        }

        public void RunTo(DateTimeOffset end) { while (Step(end)) { } }
    }

    private static DateTimeOffset At(TimeZoneInfo zone, int y, int mo, int d, int h, int mi)
    {
        var local = new DateTime(y, mo, d, h, mi, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    private static readonly TimeSpan Seventy2h = TimeSpan.FromHours(72);

    [Fact]
    public void Reaction_boundary_costs_at_most_two_wakes_a_day_in_utc_and_fires_all_six_greetings()
    {
        var start = At(TimeZoneInfo.Utc, 2026, 11, 7, 12, 0);
        var loop = new BoundaryLoop(start, TimeZoneInfo.Utc);
        loop.RunTo(start + Seventy2h);
        Console.WriteLine($"10-11 wake budget UTC 72h: {loop.Wakes} boundary wakes");
        loop.Wakes.ShouldBeLessThanOrEqualTo(6);
        loop.Plans.Select(p => p.Kind).ShouldBe(new[]
        {
            ReactionKind.NightGreeting, ReactionKind.MorningGreeting, ReactionKind.NightGreeting,
            ReactionKind.MorningGreeting, ReactionKind.NightGreeting, ReactionKind.MorningGreeting,
        });
    }

    [Fact]
    public void Reaction_boundary_is_stable_across_the_pacific_fall_back()
    {
        var zone = Pacific();
        var start = At(zone, 2026, 10, 31, 12, 0); // fall-back is 2026-11-01 02:00 local
        var loop = new BoundaryLoop(start, zone);
        loop.RunTo(start + Seventy2h);
        Console.WriteLine($"10-11 wake budget Pacific 72h across fall-back: {loop.Wakes} boundary wakes");
        loop.Wakes.ShouldBeLessThanOrEqualTo(6);
        loop.Plans.Count.ShouldBe(6);
        loop.Plans.Select(p => p.Kind).Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public void Suppressed_boundaries_are_consumed_dropped_and_never_spin()
    {
        var start = At(TimeZoneInfo.Utc, 2026, 11, 7, 12, 0);
        var loop = new BoundaryLoop(start, TimeZoneInfo.Utc) { Gates = Closed };
        loop.RunTo(start + Seventy2h);
        loop.Wakes.ShouldBeLessThanOrEqualTo(6);
        loop.Wakes.ShouldBeGreaterThan(0);
        loop.Plans.ShouldBeEmpty();

        // Random mix of suppressed and unsuppressed polls: still at most 6 wakes, never a non-positive wait.
        var rnd = new Random(1011);
        var mixed = new BoundaryLoop(start, TimeZoneInfo.Utc);
        while (true)
        {
            mixed.Gates = rnd.Next(2) == 0 ? Open : Closed;
            if (!mixed.Step(start + Seventy2h)) break;
        }
        mixed.Wakes.ShouldBeLessThanOrEqualTo(6);
        mixed.Plans.Count.ShouldBeLessThanOrEqualTo(6);
    }

    [Fact]
    public void Sleep_gap_beyond_fifteen_minutes_drops_the_missed_boundary_but_ten_minutes_still_fires()
    {
        var start = At(TimeZoneInfo.Utc, 2026, 11, 7, 12, 0);
        var loop = new BoundaryLoop(start, TimeZoneInfo.Utc);
        loop.Step(start + Seventy2h).ShouldBeTrue();              // 22:00 night greeting
        loop.Plans.Count.ShouldBe(1);

        loop.Advance(TimeSpan.FromHours(9));                       // resume at 07:00, the 06:00 is an hour old
        loop.Plans.Count.ShouldBe(1);
        loop.Until().ShouldBe(TimeSpan.FromHours(15));             // next is the following 22:00

        loop.Step(start + Seventy2h).ShouldBeTrue();              // 22:00 again
        loop.Plans.Count.ShouldBe(2);

        loop.Advance(TimeSpan.FromHours(8) + TimeSpan.FromMinutes(10)); // resume at 06:10, ten minutes late
        loop.Plans.Count.ShouldBe(3);
        loop.Plans[2].Kind.ShouldBe(ReactionKind.MorningGreeting);
    }

    [Fact]
    public void Backward_clock_jump_never_double_fires_and_never_zeroes_the_deadline()
    {
        var start = At(TimeZoneInfo.Utc, 2026, 11, 7, 4, 0);
        var loop = new BoundaryLoop(start, TimeZoneInfo.Utc);
        loop.Step(start + Seventy2h).ShouldBeTrue();              // 06:00 morning
        loop.Plans.Count.ShouldBe(1);

        loop.Wall -= TimeSpan.FromHours(2);                        // wall clock set back to 04:00 (monotonic goes on)
        loop.Until()!.Value.ShouldBeGreaterThan(TimeSpan.Zero);
        loop.Advance(TimeSpan.FromHours(2) + TimeSpan.FromMinutes(5)); // passes 06:00 a second time, now 06:05
        loop.Plans.Count.ShouldBe(1);                              // the same (date, kind) key is never re-fired

        loop.Step(start + Seventy2h).ShouldBeTrue();              // the following 22:00 still fires normally
        loop.Plans.Count.ShouldBe(2);
        loop.Plans[1].Kind.ShouldBe(ReactionKind.NightGreeting);
    }

    [Fact]
    public void Reaction_boundary_is_null_and_costs_zero_wakes_when_off_hidden_or_paused()
    {
        var start = At(TimeZoneInfo.Utc, 2026, 11, 7, 12, 0);
        foreach (var variant in new[] { "off", "hidden", "paused" })
        {
            var loop = new BoundaryLoop(start, TimeZoneInfo.Utc);
            if (variant == "off") loop.Settings = new ReactionSettings(false, true, true);
            if (variant == "hidden") loop.Hidden = true;
            if (variant == "paused") loop.Paused = true;
            loop.Until().ShouldBeNull(variant);
            loop.RunTo(start + Seventy2h);
            loop.Wakes.ShouldBe(0, variant);
        }
    }

    /// <summary>The DisabledHook plus the boundary deadline, driven by a fake wall clock = start + simulated seconds.</summary>
    private static Func<PetAgent, double, LoopInputs, LoopInputs> BoundaryHook(DateTimeOffset start)
    {
        var inner = DisabledHook();
        var coord = new ReactionCoordinator(start, TimeZoneInfo.Utc);
        return (agent, now, inputs) =>
        {
            var wall = start + TimeSpan.FromSeconds(now);
            coord.PollTime(wall, TimeSpan.FromSeconds(now), TimeOn, Open);
            return inner(agent, now, inputs) with { UntilReactionBoundary = coord.UntilReactionBoundary(wall, TimeOn, false, false) };
        };
    }

    [Fact]
    public void Resting_scenario_far_from_a_boundary_still_equals_the_phase8_literal()
    {
        var start = At(TimeZoneInfo.Utc, 2026, 11, 7, 12, 0);
        RestingWakeScenario.CountWakes(BoundaryHook(start)).ShouldBe(LoopWakeBaselineTests.Phase8RestingWakes);
    }

    [Fact]
    public void Resting_scenario_started_five_minutes_before_22_adds_exactly_one_wake()
    {
        var start = At(TimeZoneInfo.Utc, 2026, 11, 7, 21, 55);
        var wakes = RestingWakeScenario.CountWakes(BoundaryHook(start));
        Console.WriteLine($"10-11 resting 600 s from 21:55: {wakes} wakes vs {LoopWakeBaselineTests.Phase8RestingWakes} baseline");
        (wakes - LoopWakeBaselineTests.Phase8RestingWakes).ShouldBe(1);
    }
}

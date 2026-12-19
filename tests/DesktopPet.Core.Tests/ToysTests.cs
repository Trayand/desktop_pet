using DesktopPet.Core.Settings;
using DesktopPet.Core.Toys;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Toys (0.3.0): the pure toy logic. Ball physics (same simulation as the pets, both movement modes), monitor confinement, the
/// 5-minute expiry, the fetch race / carry / drop machine, laser chase targeting and its 60 s timeout, the 3-per-hour treat
/// allowance (fake clock), the falling treat, and the small pickers.
/// </summary>
public class ToysTests
{
    private const double Dt = 1.0 / 60;
    private static readonly PxRect A = new(0, 0, 1920, 1032);        // monitor A work area (taskbar below 1032)
    private static readonly PxRect B = new(1920, 0, 3840, 1032);     // monitor B, to the right
    private static WorldGeometry Two() => TestLayouts.Wg(A, B);
    private static readonly TimeSpan T0 = TimeSpan.FromSeconds(100);

    private static ToyBall Ball(MovementMode mode, double cx = 900, double feet = 1032, WorldGeometry? w = null, PxRect? area = null) =>
        new(w ?? Two(), area ?? A, 1, mode, cx, feet, T0);

    private static void Throw(ToyBall b, double vx, double vy, PxRect? area = null, WorldGeometry? w = null)
    {
        b.Hold(T0);
        b.Release(w ?? Two(), area ?? A, vx, vy, T0);
    }

    [Fact]
    public void A_ball_in_flight_keeps_its_speed_when_the_windows_are_read_again()
    {
        var b = Ball(MovementMode.Platform);
        Throw(b, 300, -400);
        b.Step(Dt);
        var (vx, vy) = (b.Vx, b.Vy);

        b.SetWorld(Two(), A);

        (b.Vx, b.Vy).ShouldBe((vx, vy));
        b.State.ShouldBe(BallState.Flying);
    }

    [Fact]
    public void A_rolling_ball_keeps_rolling_when_the_windows_are_read_again()
    {
        var b = Ball(MovementMode.Platform);
        Throw(b, 300, 0);
        for (var i = 0; i < 600 && !(b.Grounded && b.Vy == 0 && b.Vx != 0); i++) b.Step(Dt);
        b.Grounded.ShouldBeTrue();
        var vx = b.Vx;
        vx.ShouldNotBe(0);

        b.SetWorld(Two(), A);

        b.Vx.ShouldBe(vx);
    }

    private static (int Steps, int Squeaks, int Bounces) Run(ToyBall b, double seconds = 30, Action<ToyBall>? each = null)
    {
        int steps = 0, squeaks = 0, bounces = 0;
        for (var i = 0; i < seconds / Dt && b.Moving; i++)
        {
            var r = b.Step(Dt);
            steps++;
            if (r.Squeak) squeaks++;
            if (r.Bounced) bounces++;
            each?.Invoke(b);
        }
        return (steps, squeaks, bounces);
    }

    // ---------------------------------------------------------------- ball

    [Fact]
    public void Ball_is_small_next_to_a_pet()
    {
        ToyBall.SizeFor(1).ShouldBe(12);
        ToyBall.SizeFor(2).ShouldBe(24);
        ToyBall.SizeFor(0.1).ShouldBe(8);
        ToyBall.SizeFor(double.NaN).ShouldBe(12);
    }

    [Fact]
    public void Taskbar_mode_a_thrown_ball_flies_bounces_and_rests_on_the_floor()
    {
        var b = Ball(MovementMode.Platform, feet: 600);
        Throw(b, 400, -500);
        b.State.ShouldBe(BallState.Flying);
        var (_, squeaks, bounces) = Run(b);
        b.State.ShouldBe(BallState.Resting);
        b.FeetY.ShouldBe(1032, 0.001);
        bounces.ShouldBeGreaterThan(0);
        squeaks.ShouldBeGreaterThan(0);
        b.Grounded.ShouldBeTrue();
    }

    [Fact]
    public void Taskbar_mode_the_ball_stays_on_the_monitor_it_was_thrown_on()
    {
        var b = Ball(MovementMode.Platform, cx: 1800, feet: 500);
        Throw(b, 1500, -200); // hard toward monitor B
        Run(b, each: x => (x.Cx + x.Radius).ShouldBeLessThanOrEqualTo(A.Right + 1)); // float sim: within a pixel
        b.Cx.ShouldBeLessThanOrEqualTo(A.Right - b.Radius + 1);
        b.Area.ShouldBe(A);
    }

    [Fact]
    public void Taskbar_mode_the_ball_bounces_on_a_window_top_on_its_monitor()
    {
        var top = new SurfaceSegment(7, 800, 1200, 700);
        var w = Two().WithSurfaces(new[] { top });
        var b = Ball(MovementMode.Platform, cx: 1000, feet: 300, w: w);
        Throw(b, 0, 0, w: w);
        var (_, _, bounces) = Run(b);
        b.FeetY.ShouldBe(700, 0.001);
        bounces.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Confine_keeps_only_the_area_and_clips_window_tops_to_it()
    {
        var w = Two().WithSurfaces(new[] { new SurfaceSegment(1, 1800, 2100, 500), new SurfaceSegment(2, 2000, 2300, 400) });
        var c = ToyBall.Confine(w, A);
        c.WorkAreas.ShouldBe(new[] { A });
        c.Surfaces.Count.ShouldBe(1);
        c.Surfaces[0].X0.ShouldBe(1800);
        c.Surfaces[0].X1.ShouldBe(1920);
    }

    [Fact]
    public void Whole_desktop_a_thrown_ball_slides_bounces_off_the_edges_and_stops_without_falling()
    {
        var b = Ball(MovementMode.FreeRoam, cx: 1700, feet: 500);
        Throw(b, 1400, 300);
        var (_, squeaks, bounces) = Run(b, each: x =>
        {
            (x.Cx + x.Radius).ShouldBeLessThanOrEqualTo(A.Right + 0.001);
            x.FeetY.ShouldBeLessThanOrEqualTo(A.Bottom + 0.001);
        });
        bounces.ShouldBeGreaterThan(0);
        squeaks.ShouldBeGreaterThan(0);
        b.State.ShouldBe(BallState.Resting);
        b.Area.ShouldBe(A);
    }

    [Fact]
    public void Whole_desktop_a_dropped_ball_stays_where_it_is()
    {
        var b = Ball(MovementMode.FreeRoam, cx: 500, feet: 400);
        Throw(b, 0, 0);
        Run(b);
        b.State.ShouldBe(BallState.Resting);
        b.FeetY.ShouldBe(400, 0.001);
        b.Cx.ShouldBe(500, 0.001);
    }

    [Fact]
    public void A_ball_let_go_on_another_monitor_belongs_to_that_monitor()
    {
        var b = Ball(MovementMode.Platform);
        b.Hold(T0);
        b.MoveTo(2500, 400);
        b.Release(Two(), B, -1500, 0, T0);
        Run(b, each: x => (x.Cx - x.Radius).ShouldBeGreaterThanOrEqualTo(B.Left - 1));
        b.Area.ShouldBe(B);
        b.FeetY.ShouldBe(1032, 0.001);
    }

    [Fact]
    public void A_gentle_drop_does_not_squeak()
    {
        var b = Ball(MovementMode.Platform, feet: 1029);
        Throw(b, 0, 0);
        var (_, squeaks, _) = Run(b);
        squeaks.ShouldBe(0);
    }

    [Fact]
    public void Untouched_for_five_minutes_the_ball_expires_but_never_in_a_hand_or_a_mouth()
    {
        var b = Ball(MovementMode.Platform);
        b.IsExpired(T0 + TimeSpan.FromMinutes(5) - TimeSpan.FromMilliseconds(1)).ShouldBeFalse();
        b.IsExpired(T0 + TimeSpan.FromMinutes(5)).ShouldBeTrue();
        b.Touch(T0 + TimeSpan.FromMinutes(4));
        b.IsExpired(T0 + TimeSpan.FromMinutes(5)).ShouldBeFalse();
        b.IsExpired(T0 + TimeSpan.FromMinutes(9)).ShouldBeTrue();
        b.Carry(T0);
        b.IsExpired(T0 + TimeSpan.FromHours(1)).ShouldBeFalse();
        b.Hold(T0);
        b.IsExpired(T0 + TimeSpan.FromHours(1)).ShouldBeFalse();
    }

    [Fact]
    public void Held_and_carried_balls_follow_the_hand_and_roll_their_stripe()
    {
        var b = Ball(MovementMode.Platform);
        b.Carry(T0);
        var a0 = b.Angle;
        b.MoveTo(950, 1000);
        b.Cx.ShouldBe(950);
        b.CenterY.ShouldBe(1000, 0.001);
        b.Angle.ShouldNotBe(a0);
        b.Step(Dt).ShouldBe(default);
        b.Cx.ShouldBe(950);
    }

    [Fact]
    public void Switching_to_the_taskbar_makes_a_lying_ball_fall()
    {
        var b = Ball(MovementMode.FreeRoam, feet: 400);
        b.State.ShouldBe(BallState.Resting);
        b.SetMode(MovementMode.Platform);
        b.State.ShouldBe(BallState.Flying);
        Run(b);
        b.FeetY.ShouldBe(1032, 0.001);
    }

    // ---------------------------------------------------------------- fetch

    private static FetchBall LyingBall(double x = 1000) => new(x, 1026, 6, true, false, A);

    private static FetchPet Pet(int id, double cx, bool usable = true, bool reach = true, bool arrived = false, double fwd = 18) =>
        new(id, cx, 1032, cx + fwd, 1000, usable, reach, arrived);

    [Fact]
    public void Idle_game_gives_no_orders()
    {
        var g = new FetchGame();
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall(), new[] { Pet(0, 500) }, (100, 100), false, o).Kind.ShouldBe(FetchEventKind.None);
        o.ShouldBeEmpty();
    }

    [Fact]
    public void Race_sends_every_pet_on_the_balls_monitor_to_the_ball()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall(), new[] { Pet(0, 500), Pet(1, 1500), Pet(2, 2500) }, null, false, o);
        o.Count.ShouldBe(2);
        o.ShouldAllBe(x => x.Kind == FetchOrderKind.RunTo && x.X == 1000);
        o.Select(x => x.PetId).ShouldBe(new[] { 0, 1 }); // pet 2 is on monitor B
    }

    [Fact]
    public void The_first_mouth_on_the_lying_ball_picks_it_up_and_the_others_chase_the_carrier()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        var pets = new[] { Pet(0, 500), Pet(1, 1000 - 18 + 3) };
        var ev = g.Update(T0, LyingBall(), pets, (300, 300), false, o);
        ev.ShouldBe(new FetchEvent(FetchEventKind.PickedUp, 1));
        g.Stage.ShouldBe(FetchStage.Carry);
        g.CarrierId.ShouldBe(1);
        o.ShouldContain(new FetchOrder(0, FetchOrderKind.Chase, pets[1].Cx, 1032));
    }

    [Fact]
    public void A_flying_ball_cannot_be_picked_up()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall() with { Grounded = false }, new[] { Pet(1, 982) }, null, false, o).Kind.ShouldBe(FetchEventKind.None);
        g.Stage.ShouldBe(FetchStage.Race);
    }

    [Fact]
    public void A_pet_that_cannot_reach_the_level_never_picks_it_up()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall(), new[] { Pet(1, 982, reach: false) }, null, false, o).Kind.ShouldBe(FetchEventKind.None);
    }

    [Fact]
    public void Whole_desktop_pickup_needs_the_mouth_on_the_ball_in_2D()
    {
        var far = new FetchPet(1, 982, 900, 1000, 860, true, true);
        FetchGame.CanPickUp(far, LyingBall(), freeRoam: true).ShouldBeFalse();
        FetchGame.CanPickUp(far, LyingBall(), freeRoam: false).ShouldBeTrue();
        var on = far with { MouthY = 1025 };
        FetchGame.CanPickUp(on, LyingBall(), freeRoam: true).ShouldBeTrue();
    }

    [Fact]
    public void The_carrier_walks_to_below_the_cursor_and_drops_the_ball_there()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall(), new[] { Pet(1, 985), Pet(0, 300) }, (400, 200), false, o);
        o.Clear();
        g.Update(T0 + TimeSpan.FromSeconds(1), LyingBall(), new[] { Pet(1, 985), Pet(0, 300) }, (400, 200), false, o);
        o.ShouldContain(x => x.PetId == 1 && x.Kind == FetchOrderKind.CarryTo && x.X == 400);
        o.ShouldContain(x => x.PetId == 0 && x.Kind == FetchOrderKind.Chase);
        o.Clear();
        var ev = g.Update(T0 + TimeSpan.FromSeconds(2), LyingBall(), new[] { Pet(1, 400 - 18 + 5), Pet(0, 300) }, (400, 200), false, o);
        ev.ShouldBe(new FetchEvent(FetchEventKind.Dropped, 1, Arrived: true));
        g.Stage.ShouldBe(FetchStage.Idle);
        o.Where(x => x.Kind == FetchOrderKind.Stop).Select(x => x.PetId).OrderBy(x => x).ShouldBe(new[] { 0, 1 });
    }

    [Fact]
    public void A_carrier_stopped_by_an_edge_drops_the_ball_where_it_stands()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall(), new[] { Pet(1, 985) }, (400, 200), false, o);
        g.Update(T0 + TimeSpan.FromSeconds(1), LyingBall(), new[] { Pet(1, 800, arrived: true) }, (400, 200), false, o)
            .Kind.ShouldBe(FetchEventKind.Dropped);
    }

    [Fact]
    public void Chasers_give_up_after_a_few_seconds_once()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        var pets = new[] { Pet(1, 985), Pet(0, 300) };
        g.Update(T0, LyingBall(), pets, (100, 100), false, o);
        var stops = 0;
        for (var t = 0.5; t < 6; t += 0.5)
        {
            o.Clear();
            g.Update(T0 + TimeSpan.FromSeconds(t), LyingBall(), new[] { Pet(1, 985 - t * 10), Pet(0, 300) }, (100, 100), false, o);
            stops += o.Count(x => x.PetId == 0 && x.Kind == FetchOrderKind.Stop);
            if (t < FetchGame.ChaseSeconds) o.ShouldContain(x => x.PetId == 0 && x.Kind == FetchOrderKind.Chase);
            else o.ShouldNotContain(x => x.PetId == 0 && x.Kind == FetchOrderKind.Chase);
        }
        stops.ShouldBe(1);
    }

    [Fact]
    public void A_carrier_picked_up_by_the_user_drops_the_ball()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall(), new[] { Pet(1, 985) }, (100, 100), false, o);
        g.Update(T0 + TimeSpan.FromSeconds(1), LyingBall(), new[] { Pet(1, 985, usable: false) }, (100, 100), false, o)
            .ShouldBe(new FetchEvent(FetchEventKind.Dropped, 1));
    }

    [Fact]
    public void A_long_carry_drops_the_ball_at_the_cap()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall(), new[] { Pet(1, 985) }, (100, 100), false, o);
        g.Update(T0 + TimeSpan.FromSeconds(FetchGame.CarryMaxSeconds - 0.1), LyingBall(), new[] { Pet(1, 900) }, (100, 100), false, o)
            .Kind.ShouldBe(FetchEventKind.None);
        g.Update(T0 + TimeSpan.FromSeconds(FetchGame.CarryMaxSeconds), LyingBall(), new[] { Pet(1, 900) }, (100, 100), false, o)
            .Kind.ShouldBe(FetchEventKind.Dropped);
    }

    [Fact]
    public void Nobody_reaching_the_ball_ends_the_race_after_the_cap()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0 + TimeSpan.FromSeconds(FetchGame.RaceMaxSeconds), LyingBall(), new[] { Pet(0, 300) }, null, false, o)
            .Kind.ShouldBe(FetchEventKind.GaveUp);
        o.ShouldBe(new[] { new FetchOrder(0, FetchOrderKind.Stop, 0, 0) });
        g.Stage.ShouldBe(FetchStage.Idle);
    }

    [Fact]
    public void The_user_grabbing_the_ball_ends_the_race()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall() with { HeldByUser = true }, new[] { Pet(0, 300) }, null, false, o);
        g.Stage.ShouldBe(FetchStage.Idle);
        o.ShouldAllBe(x => x.Kind == FetchOrderKind.Stop);
    }

    [Fact]
    public void Carry_goal_is_clamped_into_the_balls_monitor()
    {
        var carrier = Pet(1, 500);
        FetchGame.CarryGoal((2500, 300), A, 6, false, carrier).X.ShouldBe(A.Right - 12);
        FetchGame.CarryGoal((2500, 300), A, 6, false, carrier).Y.ShouldBe(carrier.MouthY);
        var free = FetchGame.CarryGoal((700, 5000), A, 6, true, carrier);
        free.X.ShouldBe(700);
        free.Y.ShouldBe(A.Bottom - 12);
        FetchGame.CarryGoal(null, A, 6, true, carrier).ShouldBe((carrier.MouthX, carrier.MouthY));
    }

    // ---------------------------------------------------------------- laser

    [Fact]
    public void Laser_turns_itself_off_after_60_seconds()
    {
        var l = new LaserPointer();
        l.IsOn.ShouldBeFalse();
        l.TimedOut(T0).ShouldBeFalse();
        l.TurnOn(T0, 500, 500, 1);
        l.TimedOut(T0 + TimeSpan.FromSeconds(59.9)).ShouldBeFalse();
        l.TimedOut(T0 + TimeSpan.FromSeconds(60)).ShouldBeTrue();
        l.Remaining(T0 + TimeSpan.FromSeconds(45)).ShouldBe(TimeSpan.FromSeconds(15));
        l.TurnOff();
        l.TimedOut(T0 + TimeSpan.FromSeconds(90)).ShouldBeFalse();
    }

    [Fact]
    public void Laser_dot_follows_the_cursor_smoothly_and_stays_offset_from_it()
    {
        var l = new LaserPointer();
        l.TurnOn(T0, 500, 500, 2);
        (l.X, l.Y).ShouldBe((500 + 28.0, 500 + 28.0));
        var (x1, _) = l.Follow(900, 500, 2, Dt);
        x1.ShouldBeGreaterThan(528);
        x1.ShouldBeLessThan(928); // not a jump: smoothed
        for (var i = 0; i < 300; i++) l.Follow(900, 500, 2, Dt);
        (l.X, l.Y).ShouldBe((928.0, 528.0));
    }

    [Fact]
    public void Laser_dot_ignores_the_cursor_while_off()
    {
        var l = new LaserPointer();
        l.Follow(900, 500, 1, Dt).ShouldBe((0.0, 0.0));
    }

    private static LaserPet LPet(double cx = 500, bool ready = true, bool same = true) =>
        new(cx, 1032, cx + 18, 1032 - 40, 40, 81, false, same, ready);

    [Fact]
    public void Taskbar_far_dot_run_under_it()
    {
        var m = LaserChase.Plan(LPet(), 900, 1020, freeRoam: false);
        m.Kind.ShouldBe(LaserMoveKind.Run);
        m.X.ShouldBe(900);
        LaserChase.Plan(LPet(), 100, 1020, false).Dir.ShouldBe(-1);
    }

    [Fact]
    public void Taskbar_dot_within_jump_reach_pounce_too_high_watch()
    {
        LaserChase.Plan(LPet(), 518, 1032 - 40 - 50, false).Kind.ShouldBe(LaserMoveKind.Pounce);
        LaserChase.Plan(LPet(), 518, 1025, false).Kind.ShouldBe(LaserMoveKind.Pounce); // on the floor in front of the paws
        LaserChase.Plan(LPet(), 518, 600, false).Kind.ShouldBe(LaserMoveKind.Watch);    // far above the jump
    }

    [Fact]
    public void Pounce_waits_for_the_cooldown()
    {
        LaserChase.Plan(LPet(ready: false), 518, 1000, false).Kind.ShouldBe(LaserMoveKind.Watch);
        LaserChase.Plan(LPet(ready: false), 518, 1000, true).Kind.ShouldBe(LaserMoveKind.Watch);
    }

    [Fact]
    public void A_dot_on_another_monitor_is_watched()
    {
        var m = LaserChase.Plan(LPet(same: false), 2500, 500, false);
        m.Kind.ShouldBe(LaserMoveKind.Watch);
        m.Dir.ShouldBe(1);
    }

    [Fact]
    public void Whole_desktop_run_to_the_dot_and_pounce_on_it()
    {
        var p = new LaserPet(500, 600, 518, 560, 40, 0, false, true, true);
        LaserChase.Plan(p, 900, 300, true).Kind.ShouldBe(LaserMoveKind.Run);
        LaserChase.Plan(p, 520, 565, true).Kind.ShouldBe(LaserMoveKind.Pounce);
    }

    // ---------------------------------------------------------------- treats

    private static readonly DateTimeOffset U0 = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Three_treats_an_hour_then_full_until_the_first_is_an_hour_old()
    {
        var j = new TreatJar();
        j.Remaining(U0).ShouldBe(3);
        j.TryTake(U0).ShouldBeTrue();
        j.TryTake(U0 + TimeSpan.FromMinutes(10)).ShouldBeTrue();
        j.TryTake(U0 + TimeSpan.FromMinutes(20)).ShouldBeTrue();
        j.IsFull(U0 + TimeSpan.FromMinutes(21)).ShouldBeTrue();
        j.TryTake(U0 + TimeSpan.FromMinutes(30)).ShouldBeFalse();
        j.NextAt(U0 + TimeSpan.FromMinutes(30)).ShouldBe(U0 + TimeSpan.FromHours(1));
        j.IsFull(U0 + TimeSpan.FromMinutes(59)).ShouldBeTrue();
        j.IsFull(U0 + TimeSpan.FromHours(1)).ShouldBeFalse();
        j.Remaining(U0 + TimeSpan.FromHours(1)).ShouldBe(1);
        j.TryTake(U0 + TimeSpan.FromHours(1)).ShouldBeTrue();
        j.IsFull(U0 + TimeSpan.FromHours(1)).ShouldBeTrue();
    }

    [Fact]
    public void A_clock_set_far_back_does_not_lock_the_treats()
    {
        var j = new TreatJar();
        for (var i = 0; i < 3; i++) j.TryTake(U0);
        j.IsFull(U0 - TimeSpan.FromHours(3)).ShouldBeFalse();
    }

    [Fact]
    public void A_treat_falls_to_the_mouth_and_is_caught()
    {
        var t = new TreatDrop(2, 500, 0, 1);
        t.SizePx.ShouldBe(10);
        var caught = false;
        for (var i = 0; i < 600 && !caught; i++) caught = t.Step(Dt, 520, 990);
        caught.ShouldBeTrue();
        t.Caught.ShouldBeTrue();
        (t.X, t.Y).ShouldBe((520.0, 990.0));
        t.Step(Dt, 520, 990).ShouldBeFalse(); // once
    }

    [Fact]
    public void A_treat_nobody_catches_times_out()
    {
        var t = new TreatDrop(2, 500, 0, 1);
        for (var i = 0; i < 600; i++) t.Step(Dt, double.NaN, double.NaN);
        t.TimedOut.ShouldBeTrue();
        t.Caught.ShouldBeFalse();
    }

    [Fact]
    public void Treat_eases_hunger_a_little_and_never_touches_the_bowl()
    {
        var n = new NeedsTracker(new Needs(40, 70, 70), U0);
        var bowl = new BowlFood();
        n.AttachSharedFood(bowl);
        bowl.Place(U0);
        n.Snack();
        n.Current.Hunger.ShouldBe(40 + NeedsTracker.SnackAmount);
        bowl.HasFood.ShouldBeTrue();
        NeedsTracker.SnackAmount.ShouldBeLessThan(35);
    }

    // ---------------------------------------------------------------- pickers

    [Fact]
    public void Treat_goes_to_the_hungriest_usable_pet_without_one_coming()
    {
        var pets = new[]
        {
            new ToyPetInfo(0, 0, 0, 40, false, 60, true),
            new ToyPetInfo(1, 0, 0, 40, false, 20, true, HasTreatComing: true),
            new ToyPetInfo(2, 0, 0, 40, false, 30, true),
            new ToyPetInfo(3, 0, 0, 40, false, 10, false),
        };
        ToyRules.TreatPet(pets).ShouldBe(2);
        ToyRules.TreatPet(new[] { pets[3] }).ShouldBeNull();
    }

    [Fact]
    public void Ball_appears_in_front_of_the_pet_or_behind_it_at_an_edge()
    {
        var pet = new ToyPetInfo(0, 900, 1032, 40, false, 50, true);
        var (x, feet) = ToyRules.BallSpawn(pet, A, 12);
        x.ShouldBe(900 + 20 + 12);
        feet.ShouldBe(1032);
        var edge = pet with { Cx = 1900 };
        ToyRules.BallSpawn(edge, A, 12).Cx.ShouldBe(1900 - 32);
        ToyRules.BallSpawn(pet with { FacingLeft = true }, A, 12).Cx.ShouldBe(900 - 32);
        ToyRules.BallPet(new[] { pet with { Id = 3, Usable = false }, pet with { Id = 5 } })!.Value.Id.ShouldBe(5);
    }

    // ---------------------------------------------------------------- sounds

    [Fact]
    public void Toy_sounds_are_short_soft_and_distinct()
    {
        foreach (var k in new[] { ToneKind.BallSqueak, ToneKind.TreatCrunch, ToneKind.LaserChirp })
        {
            ToneSynth.DurationMs(k).ShouldBeLessThanOrEqualTo(250);
            ToneSynth.Gain(k).ShouldBeLessThanOrEqualTo(0.6);
        }
        ToneSynth.Build(ToneKind.BallSqueak, 100).ShouldNotBe(ToneSynth.Build(ToneKind.Squeak, 100));
    }

    [Fact]
    public void A_carrier_picked_up_mid_carry_drops_the_ball_without_having_brought_it()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall(), new[] { Pet(1, 985) }, (400, 200), false, o);
        var ev = g.Update(T0 + TimeSpan.FromSeconds(1), LyingBall(), new[] { Pet(1, 800, usable: false) }, (400, 200), false, o);
        ev.Kind.ShouldBe(FetchEventKind.Dropped);
        ev.Arrived.ShouldBeFalse();
    }

    [Fact]
    public void A_carry_that_runs_out_of_time_is_not_a_delivery()
    {
        var g = new FetchGame();
        g.StartRace(T0);
        var o = new List<FetchOrder>();
        g.Update(T0, LyingBall(), new[] { Pet(1, 985) }, (400, 200), false, o);
        var ev = g.Update(T0 + TimeSpan.FromSeconds(FetchGame.CarryMaxSeconds + 1), LyingBall(), new[] { Pet(1, 800) }, (400, 200), false, o);
        ev.Kind.ShouldBe(FetchEventKind.Dropped);
        ev.Arrived.ShouldBeFalse();
    }
}

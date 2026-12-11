using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Toys (0.3.0): the pet's side of toy play. Orders are leased (the controller re-issues them every frame), so a pet whose orders
/// stop goes back to normal life on its own; a held, frozen or rest-only pet never takes an order.
/// </summary>
public class PetAgentToysTests
{
    private const double Dt = 0.016;
    private const double Fwd = 18, Up = 40;

    private static (PetAgent A, PetSimulation S) Platform(double cx = 600)
    {
        var (a, s) = PetAgentTests.Make(PetAgentTests.Single(), 3, cx, 1032);
        for (var i = 0; i < 4000 && s.State != MotionState.Grounded; i++) a.Tick(Dt);
        s.State.ShouldBe(MotionState.Grounded);
        a.PlanOverride = _ => new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
        a.Reset();
        a.SetPrankMouth(Fwd, Up);
        return (a, s);
    }

    private static (PetAgent A, PetSimulation S) Free(double cx = 960, double feet = 600)
    {
        var sim = PhysicsStepTests.Sim(TestLayouts.Wg(new PxRect(0, 0, 1920, 1032)));
        sim.Place(cx, feet);
        var a = new PetAgent(sim, new BehaviorSelector(new Random(7)), new Random(8));
        a.PlanOverride = _ => new BehaviorPlan(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(300));
        a.SetMovementMode(MovementMode.FreeRoam);
        sim.Place(cx, feet);
        a.Reset();
        a.SetPrankMouth(Fwd, Up);
        return (a, sim);
    }

    /// <summary>Re-issues the order every tick, like the controller does, until <paramref name="done"/>.</summary>
    private static void Drive(PetAgent a, Action order, Func<bool> done, double maxSeconds = 20)
    {
        for (var i = 0; i < (int)(maxSeconds / Dt) && !done(); i++)
        {
            order();
            a.Tick(Dt);
        }
    }

    [Fact]
    public void Taskbar_the_pet_runs_until_its_mouth_is_at_the_ball()
    {
        var (a, s) = Platform();
        a.ToyReady.ShouldBeTrue();
        a.ToyMoveTo(900, 1026, mouthAt: true, run: true).ShouldBeTrue();
        a.ToyPlay.ShouldBe(ToyPlayStage.Move);
        a.Phase.ShouldBe(AgentPhase.Running);
        Drive(a, () => a.ToyMoveTo(900, 1026, true, true), () => a.ToyArrived);
        a.ToyArrived.ShouldBeTrue();
        (s.Cx + Fwd).ShouldBe(900, 4);
        a.View.FacingLeft.ShouldBeFalse();
    }

    [Fact]
    public void Feet_order_to_the_left_walks_there_facing_left()
    {
        var (a, s) = Platform(900);
        Drive(a, () => a.ToyMoveTo(500, 0, mouthAt: false, run: false), () => a.ToyArrived);
        s.Cx.ShouldBe(500, 4);
        a.View.FacingLeft.ShouldBeTrue();
    }

    [Fact]
    public void Orders_that_stop_coming_end_the_play_after_the_lease()
    {
        var (a, _) = Platform();
        a.ToyWatch(1).ShouldBeTrue();
        a.ToyPlay.ShouldBe(ToyPlayStage.Watch);
        for (var t = 0.0; t < PetAgent.ToyLeaseSeconds + 0.1; t += Dt) a.Tick(Dt);
        a.ToyPlay.ShouldBe(ToyPlayStage.None);
        a.Phase.ShouldNotBe(AgentPhase.Stunned);
    }

    [Fact]
    public void Picking_the_pet_up_ends_toy_play_and_a_held_pet_takes_no_orders()
    {
        var (a, _) = Platform();
        a.ToyMoveTo(900, 1026, true, true).ShouldBeTrue();
        a.Hold();
        a.ToyPlay.ShouldBe(ToyPlayStage.None);
        a.ToyReady.ShouldBeFalse();
        a.ToyMoveTo(900, 1026, true, true).ShouldBeFalse();
    }

    [Fact]
    public void Frozen_and_rest_only_pets_never_play()
    {
        var (a, _) = Platform();
        a.SetFrozen(true);
        a.ToyReady.ShouldBeFalse();
        a.ToyWatch(1).ShouldBeFalse();

        var w = PetAgentTests.Single();
        var sim = PhysicsStepTests.Sim(w);
        sim.Place(600, 1032);
        var rest = new PetAgent(sim, new BehaviorSelector(new Random(1)), new Random(2), restOnly: true);
        for (var i = 0; i < 300; i++) rest.Tick(Dt);
        rest.ToyReady.ShouldBeFalse();
        rest.ToyMoveTo(900, 1026, true, true).ShouldBeFalse();
    }

    [Fact]
    public void Taskbar_pounce_is_a_real_jump_that_lands_back_on_the_floor()
    {
        var (a, s) = Platform();
        a.ToyPounce(1).ShouldBeTrue();
        a.ToyPlay.ShouldBe(ToyPlayStage.Pounce);
        a.Phase.ShouldBe(AgentPhase.Jumping);
        var airborne = false;
        for (var i = 0; i < 300 && a.ToyPlay == ToyPlayStage.Pounce; i++)
        {
            a.Tick(Dt);
            airborne |= s.State == MotionState.Airborne;
        }
        airborne.ShouldBeTrue();
        a.ToyPlay.ShouldBe(ToyPlayStage.Watch);
        s.State.ShouldBe(MotionState.Grounded);
        s.FeetY.ShouldBe(1032, 0.5);
        a.ToyReady.ShouldBeTrue();
    }

    [Fact]
    public void A_pouncing_pet_takes_no_new_orders_until_it_lands()
    {
        var (a, _) = Platform();
        a.ToyPounce(0).ShouldBeTrue();
        a.ToyReady.ShouldBeFalse();
        a.ToyMoveTo(100, 1026, true, true).ShouldBeFalse();
    }

    [Fact]
    public void Whole_desktop_the_pet_goes_to_the_dot_in_2D_and_pounces_on_the_spot()
    {
        var (a, s) = Free();
        Drive(a, () => a.ToyMoveTo(1300, 400, mouthAt: true, run: true), () => a.ToyArrived);
        a.ToyArrived.ShouldBeTrue();
        (s.Cx + Fwd).ShouldBe(1300, 6);
        (s.FeetY - Up).ShouldBe(400, 6);
        var feet = s.FeetY;
        a.ToyPounce(1).ShouldBeTrue();
        a.View.Anim.ShouldBe("jump");
        for (var t = 0.0; t < PetAgent.ToyPounceSeconds + 0.05; t += Dt) a.Tick(Dt);
        a.ToyPlay.ShouldBe(ToyPlayStage.Watch);
        s.FeetY.ShouldBe(feet, 12); // only the leftover glide of the arrival; the pounce itself is a pose on the spot
    }

    [Fact]
    public void Eating_a_treat_shows_eat_then_happy_then_back_to_normal()
    {
        var (a, _) = Platform();
        a.ToyEat().ShouldBeTrue();
        a.ToyPlay.ShouldBe(ToyPlayStage.Eat);
        a.View.Anim.ShouldBe("eat");
        for (var t = 0.0; t < PetAgent.ToyEatSeconds + 0.1; t += Dt) a.Tick(Dt);
        a.View.Anim.ShouldBe("happy");
        for (var t = 0.0; t < PetAgent.ToyHappySeconds + 0.1; t += Dt) a.Tick(Dt);
        a.ToyPlay.ShouldBe(ToyPlayStage.None);
    }

    [Fact]
    public void A_ball_on_another_floor_is_not_walkable()
    {
        var (a, _) = Platform();
        a.CanWalkToToy(900, 1032).ShouldBeTrue();
        a.CanWalkToToy(900, 700).ShouldBeFalse();
        a.CanWalkToToy(double.NaN, 1032).ShouldBeFalse();
    }

    [Fact]
    public void A_pet_sleeping_where_it_stands_does_not_join_the_toys()
    {
        var (a, _) = Platform();
        a.PlayNap(TimeSpan.FromSeconds(60), 1).ShouldBeTrue();
        a.View.Anim.ShouldBe("sleep");
        a.ToyReady.ShouldBeFalse();
    }
}

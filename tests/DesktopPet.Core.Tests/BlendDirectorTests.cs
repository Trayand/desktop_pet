using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class BlendDirectorTests
{
    private static TimeSpan S(double v) => TimeSpan.FromSeconds(v);

    /// <summary>Pack with the given strips; every strip has 4 frames at 8 fps unless overridden.</summary>
    private static LoadedPack Pack(IReadOnlyDictionary<string, int> strips)
    {
        var anims = strips.ToDictionary(k => k.Key, k => new AnimationDef(k.Key + ".png", 8));
        return new LoadedPack("dir", "p", new PackManifest(2, 64, 64, anims), false, strips);
    }

    private static LoadedPack V1() => Pack(new Dictionary<string, int> { ["idle"] = 4, ["walk"] = 4, ["held"] = 1, ["jump"] = 4 });

    private static LoadedPack Rich() => Pack(new Dictionary<string, int>
    {
        ["idle"] = 4, ["walk"] = 4, ["held"] = 1, ["jump"] = 4, ["jump_ant"] = 2, ["land"] = 3, ["land_hard"] = 5, ["turn"] = 3,
        ["fidget_look"] = 4, ["fidget_yawn"] = 8, ["fidget_stretch"] = 24,
    });

    private static ExpressionState On() { var e = new ExpressionState(new Random(1)); e.SetEnabled(true); return e; }

    private static BlendDirector Dir(int seed = 7, bool on = true)
    {
        var d = new BlendDirector(new Random(seed));
        d.SetEnabled(on);
        return d;
    }

    private static BlendView Idle(double animStart = 0, bool left = false)
        => new("idle", left, false, true, S(animStart));

    private static BlendView Anim(string anim, double animStart, bool moving = false)
        => new(anim, false, moving, false, S(animStart));

    [Fact]
    public void Disabled_returns_null_and_no_deadlines()
    {
        var d = Dir(on: false);
        var e = On();
        var pack = Rich();
        d.Update(S(1), Anim("jump_ant", 1), pack, e, null).ShouldBeNull();
        d.Update(S(100), Idle(), pack, e, null).ShouldBeNull();
        d.UntilClip(S(100)).ShouldBeNull();
        d.UntilFidget(S(100)).ShouldBeNull();
        d.Enabled.ShouldBeFalse();
    }

    [Fact]
    public void Anticipation_shows_frame_0_then_frame_1_and_never_beyond()
    {
        var d = Dir();
        var e = On();
        var pack = Rich();
        var f0 = d.Update(S(10), Anim("jump_ant", 10, moving: false), pack, e, null)!.Value;
        f0.Animation.ShouldBe("jump_ant");
        f0.Index.ShouldBe(0);
        d.UntilClip(S(10)).ShouldNotBeNull();
        var f1 = d.Update(S(10.07), Anim("jump_ant", 10), pack, e, null)!.Value;
        f1.Index.ShouldBe(1);
        var late = d.Update(S(10.5), Anim("jump_ant", 10), pack, e, null)!.Value;
        late.Index.ShouldBe(1);
        d.UntilClip(S(10.5)).ShouldBeNull();
    }

    [Fact]
    public void Anticipation_without_art_is_a_no_op_even_when_jump_is_declared()
    {
        var d = Dir();
        d.Update(S(1), Anim("jump_ant", 1), V1(), On(), null).ShouldBeNull();
        d.UntilClip(S(1)).ShouldBeNull();
    }

    [Fact]
    public void Landing_settle_spans_exactly_the_stun()
    {
        var d = Dir();
        var e = On();
        var pack = Rich();
        var first = d.Update(S(5), Anim("land", 5), pack, e, null)!.Value;
        first.Animation.ShouldBe("land");
        first.Index.ShouldBe(0);
        d.Update(S(5.49), Anim("land", 5), pack, e, null)!.Value.Index.ShouldBe(2);
        // Frames are 0.5/3 s apart: frame 1 starts at ~0.1667 s.
        d.Update(S(5.2), Anim("land", 5), pack, e, null)!.Value.Index.ShouldBe(1);
        PetAgent.StunSeconds.ShouldBe(0.5);
    }

    [Fact]
    public void Land_hard_uses_its_own_strip_else_the_land_strip_else_nothing()
    {
        var e = On();
        Dir().Update(S(1), Anim("land_hard", 1), Rich(), e, null)!.Value.Animation.ShouldBe("land_hard");

        var landOnly = Pack(new Dictionary<string, int> { ["idle"] = 4, ["walk"] = 4, ["held"] = 1, ["land"] = 3 });
        Dir().Update(S(1), Anim("land_hard", 1), landOnly, On(), null)!.Value.Animation.ShouldBe("land");

        Dir().Update(S(1), Anim("land_hard", 1), V1(), On(), null).ShouldBeNull();
        Dir().Update(S(1), Anim("land", 1), V1(), On(), null).ShouldBeNull();
    }

    [Fact]
    public void Turn_clip_runs_0_15_seconds_then_stops()
    {
        var d = Dir();
        var e = On();
        var pack = Rich();
        d.Update(S(1), new BlendView("walk", false, true, false, S(0)), pack, e, null).ShouldBeNull(); // first sighting
        var t = d.Update(S(2), new BlendView("walk", true, true, false, S(0)), pack, e, null)!.Value;
        t.Animation.ShouldBe("turn");
        t.Index.ShouldBe(0);
        d.Update(S(2.1), new BlendView("walk", true, true, false, S(0)), pack, e, null)!.Value.Index.ShouldBe(2);
        d.Update(S(2.16), new BlendView("walk", true, true, false, S(0)), pack, e, null).ShouldBeNull();
    }

    [Fact]
    public void Turn_without_art_is_null_and_flips_inside_half_a_second_start_one_clip()
    {
        var d = Dir();
        var noTurn = V1();
        d.Update(S(1), new BlendView("walk", false, true, false, S(0)), noTurn, On(), null).ShouldBeNull();
        d.Update(S(2), new BlendView("walk", true, true, false, S(0)), noTurn, On(), null).ShouldBeNull();

        var d2 = Dir();
        var e = On();
        var pack = Rich();
        d2.Update(S(1), new BlendView("walk", false, true, false, S(0)), pack, e, null);
        d2.Update(S(2), new BlendView("walk", true, true, false, S(0)), pack, e, null).ShouldNotBeNull();
        // Second flip 0.2 s later is debounced: no new clip is started (the first one is still running, from 2.0).
        var again = d2.Update(S(2.1), new BlendView("walk", false, true, false, S(0)), pack, e, null)!.Value;
        again.Index.ShouldBe(2); // still the first clip, elapsed 0.1 s
        d2.Update(S(2.2), new BlendView("walk", false, true, false, S(0)), pack, e, null).ShouldBeNull();
    }

    [Fact]
    public void Fidget_starts_after_its_due_time_lasts_at_most_one_second_and_ends()
    {
        var d = Dir();
        var e = On();
        var pack = Rich();
        d.Update(S(0), Idle(), pack, e, null).ShouldBeNull(); // arms the scheduler
        d.UntilFidget(S(0)).ShouldNotBeNull();
        d.UntilFidget(S(0))!.Value.ShouldBeInRange(S(20), S(60));

        var due = S(61);
        var f = d.Update(due, Idle(), pack, e, null)!.Value;
        f.Animation.ShouldStartWith("fidget_");
        f.Index.ShouldBe(0);
        d.UntilClip(due).ShouldNotBeNull();
        d.UntilClip(due)!.Value.ShouldBeLessThanOrEqualTo(S(1.0));

        d.Update(due + S(0.999), Idle(), pack, e, null).ShouldNotBeNull();
        d.Update(due + S(1.001), Idle(), pack, e, null).ShouldBeNull();
        d.UntilClip(due + S(1.001)).ShouldBeNull();
        d.UntilFidget(due + S(1.001))!.Value.ShouldBeGreaterThanOrEqualTo(S(19));
    }

    [Fact]
    public void Fidget_deadline_exists_only_while_resting_idle()
    {
        var d = Dir();
        var e = On();
        var pack = Rich();
        d.Update(S(0), Idle(), pack, e, null);
        d.UntilFidget(S(1)).ShouldNotBeNull();
        d.Update(S(2), new BlendView("walk", false, true, false, S(0)), pack, e, null);
        d.UntilFidget(S(2)).ShouldBeNull();
        d.Update(S(3), new BlendView("sit", false, false, false, S(0)), pack, e, null);
        d.UntilFidget(S(3)).ShouldBeNull();
        d.UntilClip(S(3)).ShouldBeNull();
    }

    [Fact]
    public void Fidget_never_starts_when_not_resting_idle_and_is_cut_when_the_pet_moves()
    {
        var d = Dir();
        var e = On();
        var pack = Rich();
        d.Update(S(0), Idle(), pack, e, null);
        d.Update(S(100), new BlendView("walk", false, true, false, S(0)), pack, e, null).ShouldBeNull();

        var f = d.Update(S(101), Idle(), pack, e, null);
        f.ShouldNotBeNull(); // due, now resting-idle again
        d.Update(S(101.2), new BlendView("walk", false, true, false, S(0)), pack, e, null).ShouldBeNull();
    }

    [Fact]
    public void Missing_fidget_art_reschedules_without_repeated_wakes()
    {
        var d = Dir();
        var e = On();
        var pack = V1();
        d.Update(S(0), Idle(), pack, e, null);
        d.Update(S(70), Idle(), pack, e, null).ShouldBeNull();
        var until = d.UntilFidget(S(70))!.Value;
        until.ShouldBeGreaterThanOrEqualTo(S(19)); // rescheduled, not due again
    }

    [Fact]
    public void Broken_fidget_animation_is_skipped_and_rescheduled()
    {
        var d = Dir();
        var e = On();
        var pack = Pack(new Dictionary<string, int> { ["idle"] = 4, ["walk"] = 4, ["held"] = 1, ["fidget_look"] = 4 });
        var broken = new HashSet<string> { "fidget_look" };
        d.Update(S(0), Idle(), pack, e, broken);
        d.Update(S(70), Idle(), pack, e, broken).ShouldBeNull();
        d.UntilFidget(S(70))!.Value.ShouldBeGreaterThanOrEqualTo(S(19));
        d.UntilClip(S(70)).ShouldBeNull();
    }

    [Fact]
    public void Same_seed_gives_identical_frame_sequences_over_60_seconds()
    {
        List<string> Run()
        {
            var d = Dir(seed: 3);
            var e = On();
            var pack = Rich();
            var log = new List<string>();
            for (double t = 0; t <= 60; t += 0.05)
            {
                var f = d.Update(S(t), Idle(), pack, e, null);
                log.Add(f is { } x ? $"{x.Animation}:{x.Index}" : "-");
            }
            return log;
        }
        var a = Run();
        var b = Run();
        a.ShouldBe(b);
        a.Any(s => s.StartsWith("fidget_")).ShouldBeTrue();
    }

    [Fact]
    public void Disabling_clears_a_running_clip_and_reenabling_rearms_the_timer()
    {
        var d = Dir();
        var e = On();
        var pack = Rich();
        d.Update(S(0), Idle(), pack, e, null);
        d.Update(S(61), Idle(), pack, e, null).ShouldNotBeNull();
        d.SetEnabled(false);
        d.Update(S(61.1), Idle(), pack, e, null).ShouldBeNull();
        d.UntilClip(S(61.1)).ShouldBeNull();
        d.SetEnabled(true);
        d.Update(S(200), Idle(), pack, e, null).ShouldBeNull(); // re-armed at 200, not due
        d.UntilFidget(S(200))!.Value.ShouldBeGreaterThanOrEqualTo(S(19));
    }

    [Fact]
    public void Anticipation_takes_priority_over_a_running_fidget()
    {
        var d = Dir();
        var e = On();
        var pack = Rich();
        d.Update(S(0), Idle(), pack, e, null);
        d.Update(S(61), Idle(), pack, e, null).ShouldNotBeNull();
        d.Update(S(61.2), Anim("jump_ant", 61.2), pack, e, null)!.Value.Animation.ShouldBe("jump_ant");
        d.UntilFidget(S(61.2)).ShouldBeNull();
    }
}

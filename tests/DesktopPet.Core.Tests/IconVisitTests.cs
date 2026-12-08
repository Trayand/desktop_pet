using DesktopPet.Core.Shell;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class IconVisitTests
{
    private static readonly IconTarget Target = new("h", 500, 800, 48, 200);
    private static readonly IconVisitInput Walking = new(false, true, true);
    private static readonly IconVisitInput Arrived = new(true, true, true);
    private static readonly IconVisitInput Lost = new(false, false, true);
    private static readonly IconVisitInput Denied = new(false, true, false);

    private static TimeSpan T(double s) => TimeSpan.FromSeconds(s);

    private static IconVisit Make(int seed = 1, bool left = true) => new(Target, left, new Random(seed));

    /// <summary>Drives to the start of Sitting; returns the time the Sitting phase began.</summary>
    private static double ToSitting(IconVisit v)
    {
        v.Step(T(0), Walking).Phase.ShouldBe(IconVisitPhase.Approaching);
        v.Step(T(1), Arrived).Phase.ShouldBe(IconVisitPhase.Hopping);
        v.Step(T(1.5), Walking).Phase.ShouldBe(IconVisitPhase.Sitting);
        return 1.5;
    }

    [Fact]
    public void Approaching_WalksWithoutGlide()
    {
        var s = Make().Step(T(0), Walking);
        s.Phase.ShouldBe(IconVisitPhase.Approaching);
        s.Anim.ShouldBe("walk");
        s.GlideTo.ShouldBeNull();
        s.ReleaseToPhysics.ShouldBeFalse();
        s.Ended.ShouldBeNull();
    }

    [Fact]
    public void Arrival_StartsHopToIconTop()
    {
        var v = Make();
        v.Step(T(0), Walking);
        var s = v.Step(T(1), Arrived);
        s.Phase.ShouldBe(IconVisitPhase.Hopping);
        s.Anim.ShouldBe("jump");
        s.GlideTo.ShouldBe(new PxPoint(500, 800));
    }

    [Fact]
    public void Hop_ThenSit_AfterHalfSecond()
    {
        var v = Make();
        v.Step(T(0), Walking);
        v.Step(T(1), Arrived);
        v.Step(T(1.4), Walking).Phase.ShouldBe(IconVisitPhase.Hopping);
        var s = v.Step(T(1.5), Walking);
        s.Phase.ShouldBe(IconVisitPhase.Sitting);
        s.Anim.ShouldBe("sit");
        s.GlideTo.ShouldBeNull();
    }

    [Fact]
    public void FullVisit_Completes_AndReleases()
    {
        var v = Make();
        double t = ToSitting(v);
        v.Step(T(t + 4.9), Walking).Phase.ShouldBe(IconVisitPhase.Sitting);
        var push = v.Step(T(t + 8.0), Walking);
        push.Phase.ShouldBe(IconVisitPhase.Pushing);
        push.Anim.ShouldBe("walk");
        push.FastFrames.ShouldBeTrue();
        var dis = v.Step(T(t + 8.0 + 1.5), Walking);
        dis.Phase.ShouldBe(IconVisitPhase.Dismounting);
        dis.ReleaseToPhysics.ShouldBeTrue();
        var done = v.Step(T(t + 11), Walking);
        done.Phase.ShouldBe(IconVisitPhase.Done);
        done.Ended.ShouldBe(IconVisitEnd.Completed);
    }

    [Fact]
    public void Push_FacesTowardIconSide()
    {
        var left = Make(left: true);
        double t = ToSitting(left);
        left.Step(T(t + 8), Walking).FacingLeft.ShouldBeFalse();

        var right = Make(left: false);
        t = ToSitting(right);
        right.Step(T(t + 8), Walking).FacingLeft.ShouldBeTrue();
    }

    [Fact]
    public void IconLost_WhileSitting_Dismounts()
    {
        var v = Make();
        double t = ToSitting(v);
        var s = v.Step(T(t + 1), Lost);
        s.Phase.ShouldBe(IconVisitPhase.Dismounting);
        s.ReleaseToPhysics.ShouldBeTrue();
        s.Ended.ShouldBe(IconVisitEnd.IconLost);
        v.Step(T(t + 2), Walking).Ended.ShouldBe(IconVisitEnd.IconLost);
    }

    [Fact]
    public void IconLost_WhileHopping_Dismounts()
    {
        var v = Make();
        v.Step(T(0), Walking);
        v.Step(T(1), Arrived);
        var s = v.Step(T(1.2), Lost);
        s.Ended.ShouldBe(IconVisitEnd.IconLost);
        s.ReleaseToPhysics.ShouldBeTrue();
    }

    [Fact]
    public void GateDenied_DuringApproach_EndsAndReleases()
    {
        var v = Make();
        v.Step(T(0), Walking);
        var s = v.Step(T(2), Denied);
        s.Phase.ShouldBe(IconVisitPhase.Done);
        s.Ended.ShouldBe(IconVisitEnd.GateDenied);
        s.ReleaseToPhysics.ShouldBeTrue();
    }

    [Fact]
    public void GateDenied_WhileSitting_EndsAndReleases()
    {
        var v = Make();
        double t = ToSitting(v);
        var s = v.Step(T(t + 1), Denied);
        s.Ended.ShouldBe(IconVisitEnd.GateDenied);
        s.ReleaseToPhysics.ShouldBeTrue();
    }

    [Fact]
    public void ApproachLongerThan30s_TimesOut()
    {
        var v = Make();
        v.Step(T(0), Walking);
        v.Step(T(30), Walking).Ended.ShouldBeNull();
        var s = v.Step(T(30.5), Walking);
        s.Ended.ShouldBe(IconVisitEnd.Timeout);
        s.ReleaseToPhysics.ShouldBeTrue();
    }

    [Fact]
    public void AfterDone_Idempotent()
    {
        var v = Make();
        v.Step(T(0), Walking);
        v.Step(T(40), Walking).Ended.ShouldBe(IconVisitEnd.Timeout);
        for (int i = 0; i < 3; i++)
        {
            var s = v.Step(T(41 + i), Arrived);
            s.Phase.ShouldBe(IconVisitPhase.Done);
            s.Ended.ShouldBe(IconVisitEnd.Timeout);
        }
    }

    [Fact]
    public void SitDuration_AlwaysBetween5And8Seconds_Over200Seeds()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var v = Make(seed);
            double t = ToSitting(v);
            v.Step(T(t + 4.99), Walking).Phase.ShouldBe(IconVisitPhase.Sitting);
            v.Step(T(t + 8.0), Walking).Phase.ShouldBe(IconVisitPhase.Pushing);
        }
    }

    [Fact]
    public void OnlyExistingAnimationNames()
    {
        var allowed = new[] { "walk", "jump", "sit", "idle" };
        var v = Make();
        double t = ToSitting(v);
        for (double x = 0; x < 14; x += 0.25)
            allowed.ShouldContain(v.Step(T(t + x), Walking).Anim);
    }
}

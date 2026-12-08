using System.Reflection;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class IconPlayDirectorTests
{
    private sealed class Rig
    {
        public FakePrankClock Clock = new();
        public FakeDesktopShell Shell = new();
        public ShellHealth Health;
        public IconPlayCadence Cadence;
        public IconPlayDirector Director;
        public PetFloor Floor = new(1000, 0, 2000);

        public Rig(int seed = 1)
        {
            Health = new ShellHealth(Clock);
            Cadence = new IconPlayCadence(Clock);
            Director = new IconPlayDirector(Shell, Health, Cadence, Clock, new Random(seed));
            Shell.Icons.Add(new IconSnapshot("h1", 500, 900, true));
            Clock.Advance(TimeSpan.FromSeconds(61)); // past start grace
        }

        public IconPlayInputs In(bool may = true, bool arrived = false, PetFloor? floor = null, long? surface = null) =>
            new(may, floor ?? Floor, surface, Array.Empty<PxRect>(), 100, 1.0, arrived, ActivityLevel.Normal);

        public void Advance(double s) => Clock.Advance(TimeSpan.FromSeconds(s));

        public IconPlayDirective Start()
        {
            var d = Director.Update(In());
            d.TargetChanged.ShouldBeTrue();
            return d;
        }
    }

    [Fact]
    public void NotDue_NoReaderCall()
    {
        var r = new Rig();
        r.Cadence.NoteStarted();
        r.Director.Update(r.In()).ShouldBe(IconPlayDirective.None);
        r.Shell.ReadCount.ShouldBe(0);
        r.Director.UntilNext()!.Value.ShouldBeGreaterThan(TimeSpan.FromMinutes(9));
    }

    [Fact]
    public void GateFalse_NoReaderCall_AndLoopDoesNotSpin()
    {
        var r = new Rig();
        r.Director.Update(r.In(may: false)).ShouldBe(IconPlayDirective.None);
        r.Shell.ReadCount.ShouldBe(0);
        r.Director.UntilNext()!.Value.ShouldBeGreaterThan(TimeSpan.Zero);
    }

    [Fact]
    public void NoFloor_NoReaderCall()
    {
        var r = new Rig();
        r.Director.Update(new IconPlayInputs(true, null, null, Array.Empty<PxRect>(), 100, 1, false, ActivityLevel.Normal));
        r.Shell.ReadCount.ShouldBe(0);
    }

    [Fact]
    public void PetOnWindowSurface_NoReaderCall()
    {
        var r = new Rig();
        r.Director.Update(r.In(surface: 7));
        r.Shell.ReadCount.ShouldBe(0);
    }

    [Fact]
    public void Due_OneRead_StartsVisit_WithFloorTarget()
    {
        var r = new Rig();
        var d = r.Start();
        r.Shell.ReadCount.ShouldBe(1);
        d.AgentTarget.ShouldNotBeNull();
        d.AgentTarget!.Value.Cx.ShouldBe(537);
        d.AgentTarget.Value.FeetY.ShouldBe(1000);
        d.AgentTarget.Value.SurfaceId.ShouldBeNull();
        r.Director.VisitActive.ShouldBeTrue();
        r.Director.LatestSnapshot.ShouldNotBeNull();
        r.Cadence.UntilNext()!.Value.ShouldBeGreaterThan(TimeSpan.FromMinutes(9));
    }

    [Fact]
    public void IconsHidden_NoVisit_WaitsSixtySeconds_CadenceNotConsumed()
    {
        var r = new Rig();
        r.Shell.IconsHidden = true;
        r.Director.Update(r.In()).ShouldBe(IconPlayDirective.None);
        r.Shell.ReadCount.ShouldBe(1);
        r.Director.UntilNext()!.Value.ShouldBeGreaterThanOrEqualTo(TimeSpan.FromSeconds(59));
        r.Cadence.IsDue().ShouldBeTrue();
        r.Advance(30);
        r.Director.Update(r.In());
        r.Shell.ReadCount.ShouldBe(1);
    }

    [Fact]
    public void NoTarget_WaitsSixtySeconds_CadenceNotConsumed()
    {
        var r = new Rig();
        r.Shell.Icons.Clear();
        r.Director.Update(r.In()).ShouldBe(IconPlayDirective.None);
        r.Cadence.IsDue().ShouldBeTrue();
        r.Director.VisitActive.ShouldBeFalse();
        r.Advance(61);
        r.Director.Update(r.In());
        r.Shell.ReadCount.ShouldBe(2);
    }

    [Fact]
    public void FullVisit_HopsSitsPushesAndReleases()
    {
        var r = new Rig();
        r.Start();
        r.Advance(1);
        var hop = r.Director.Update(r.In(arrived: true));
        hop.GlideTo.ShouldBe(new PxPoint(537, 904));
        hop.FreezeAgent.ShouldBeTrue();
        r.Advance(0.6);
        var sit = r.Director.Update(r.In(arrived: true));
        sit.Anim.ShouldBe("sit");
        sit.FreezeAgent.ShouldBeTrue();
        r.Advance(8.1);
        var push = r.Director.Update(r.In(arrived: true));
        push.Anim.ShouldBe("walk");
        push.FastFrames.ShouldBeTrue();
        r.Advance(1.6);
        var end = r.Director.Update(r.In(arrived: true));
        end.ReleaseToPhysics.ShouldBeTrue();
        end.FreezeAgent.ShouldBeFalse();
        end.AgentTarget.ShouldBeNull();
        end.TargetChanged.ShouldBeTrue();
        r.Director.VisitActive.ShouldBeFalse();
        r.Shell.WriteCount.ShouldBe(0);
    }

    [Fact]
    public void SitLastsFiveToEightSeconds()
    {
        var r = new Rig();
        r.Start();
        r.Advance(1);
        r.Director.Update(r.In(arrived: true));
        r.Advance(0.6);
        r.Director.Update(r.In(arrived: true)).Anim.ShouldBe("sit");
        r.Advance(4.5);
        r.Director.Update(r.In(arrived: true)).Anim.ShouldBe("sit");
    }

    [Fact]
    public void IconMovedMoreThanFour_ReleasesImmediately()
    {
        var r = new Rig();
        r.Start();
        r.Advance(1);
        r.Director.Update(r.In(arrived: true));
        r.Advance(1.2);
        r.Shell.Icons[0] = r.Shell.Icons[0] with { X = 520 };
        var d = r.Director.Update(r.In(arrived: true));
        d.ReleaseToPhysics.ShouldBeTrue();
        r.Director.VisitActive.ShouldBeFalse();
    }

    [Fact]
    public void IconMovedWithinTolerance_Continues()
    {
        var r = new Rig();
        r.Start();
        r.Advance(1);
        r.Director.Update(r.In(arrived: true));
        r.Advance(1.2);
        r.Shell.Icons[0] = r.Shell.Icons[0] with { X = 503 };
        r.Director.Update(r.In(arrived: true)).ReleaseToPhysics.ShouldBeFalse();
    }

    [Fact]
    public void IconMissing_ReleasesImmediately()
    {
        var r = new Rig();
        r.Start();
        r.Advance(1);
        r.Director.Update(r.In(arrived: true));
        r.Advance(1.2);
        r.Shell.Icons.Clear();
        r.Director.Update(r.In(arrived: true)).ReleaseToPhysics.ShouldBeTrue();
    }

    [Fact]
    public void PositionReadFailure_ReleasesAndFeedsHealth()
    {
        var r = new Rig();
        r.Start();
        r.Advance(1);
        r.Director.Update(r.In(arrived: true));
        r.Advance(1.2);
        r.Shell.ReadFailure = ShellFailure.NotReady;
        r.Director.Update(r.In(arrived: true)).ReleaseToPhysics.ShouldBeTrue();
        r.Health.State.ShouldBe(ShellHealthState.NotReady);
    }

    [Fact]
    public void PositionReads_AtMostOncePerSecond()
    {
        var r = new Rig();
        r.Start();
        r.Advance(1);
        r.Director.Update(r.In(arrived: true));
        int before = r.Shell.ReadCount;
        for (int k = 0; k < 8; k++)
        {
            r.Advance(0.1);
            r.Director.Update(r.In(arrived: true));
        }
        (r.Shell.ReadCount - before).ShouldBeLessThanOrEqualTo(1);
    }

    [Fact]
    public void GateTurnsFalseMidVisit_ReleasesQuietly()
    {
        var r = new Rig();
        r.Start();
        r.Advance(1);
        r.Director.Update(r.In(arrived: true));
        r.Advance(0.2);
        var d = r.Director.Update(r.In(may: false, arrived: true));
        d.ReleaseToPhysics.ShouldBeTrue();
        d.AgentTarget.ShouldBeNull();
        r.Director.VisitActive.ShouldBeFalse();
    }

    [Fact]
    public void ApproachTimeout_ClearsTarget()
    {
        var r = new Rig();
        r.Start();
        r.Advance(31);
        var d = r.Director.Update(r.In());
        d.ReleaseToPhysics.ShouldBeTrue();
        d.AgentTarget.ShouldBeNull();
        r.Director.VisitActive.ShouldBeFalse();
    }

    [Fact]
    public void Unsupported_FailsClosed_NoFurtherCalls_UntilNextNull()
    {
        var r = new Rig();
        r.Shell.ReadFailure = ShellFailure.Unsupported;
        r.Director.Update(r.In()).ShouldBe(IconPlayDirective.None);
        r.Health.State.ShouldBe(ShellHealthState.DisabledUntilRestart);
        r.Director.UntilNext().ShouldBeNull();
        int reads = r.Shell.ReadCount;
        for (int k = 0; k < 100; k++)
        {
            r.Advance(30);
            r.Director.Update(r.In());
        }
        r.Shell.ReadCount.ShouldBe(reads);
        r.Director.VisitActive.ShouldBeFalse();
    }

    [Fact]
    public void SnapshotReads_ThrottledToOnePerTenSeconds()
    {
        var r = new Rig();
        r.Shell.ReadFailure = ShellFailure.NotReady;
        r.Director.Update(r.In());
        r.Shell.ReadFailure = ShellFailure.None;
        r.Advance(1);
        r.Director.Update(r.In());
        r.Shell.ReadCount.ShouldBe(1);
    }

    [Fact]
    public void ConstantTimeouts_AreBoundedOverTenMinutes()
    {
        var r = new Rig();
        r.Shell.ReadFailure = ShellFailure.Timeout;
        for (int s = 0; s < 600; s++)
        {
            r.Director.Update(r.In());
            r.Advance(1);
        }
        // Three reads (10 s apart) then a 60 s cooldown: at most ~3 per 70 s.
        r.Shell.ReadCount.ShouldBeLessThanOrEqualTo(30);
        r.Shell.ReadCount.ShouldBeLessThanOrEqualTo(600 / 10);
    }

    [Fact]
    public void TaskbarCreated_InvalidatesOnce_AndClearsBackoff()
    {
        var r = new Rig();
        r.Shell.ReadFailure = ShellFailure.NotReady;
        r.Director.Update(r.In());
        r.Health.CanAttempt().ShouldBeFalse();
        int inv = r.Shell.InvalidateCount;
        r.Director.OnTaskbarCreated();
        (r.Shell.InvalidateCount - inv).ShouldBe(1);
        r.Health.CanAttempt().ShouldBeTrue();
    }

    [Fact]
    public void OnResume_StartsCadenceGrace()
    {
        var r = new Rig();
        r.Director.OnResume();
        r.Director.Update(r.In());
        r.Shell.ReadCount.ShouldBe(0);
        r.Director.UntilNext()!.Value.ShouldBeGreaterThan(TimeSpan.FromSeconds(50));
    }

    [Fact]
    public void Reset_DropsVisit()
    {
        var r = new Rig();
        r.Start();
        r.Director.Reset();
        r.Director.VisitActive.ShouldBeFalse();
    }

    [Fact]
    public void DeadObject_InvalidatesReader()
    {
        var r = new Rig();
        r.Shell.ReadFailure = ShellFailure.DeadObject;
        r.Director.Update(r.In());
        r.Shell.InvalidateCount.ShouldBe(1);
    }

    [Fact]
    public void NeverWrites_AndHoldsNoWriterType()
    {
        var r = new Rig();
        r.Start();
        r.Shell.WriteCount.ShouldBe(0);

        var t = typeof(IconPlayDirector);
        foreach (var c in t.GetConstructors())
            foreach (var p in c.GetParameters())
                typeof(IDesktopIconWriter).IsAssignableFrom(p.ParameterType).ShouldBeFalse();
        foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            typeof(IDesktopIconWriter).IsAssignableFrom(f.FieldType).ShouldBeFalse();
        t.GetConstructors().Single().GetParameters()[0].ParameterType.ShouldBe(typeof(IDesktopShellReader));
    }
}

using DesktopPet.Core.Prank;
using DesktopPet.Core.Tests.Fakes;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// The cursor prank machine (owner feedback 2026-12-11): the pet walks to the cursor first and the cursor is never moved before
/// contact; after contact the cursor follows the pet's mouth in bounded steps; every release rule still holds.
/// </summary>
public class CursorGrabMachineTests
{
    private static readonly PxRect Work = new(0, 0, 1920, 1040);
    private static readonly PxPoint Target = new(500, 500);

    private readonly FakeCursorPort _cur = new() { Position = new PxPoint(100, 100), Idle = TimeSpan.FromSeconds(30) };
    private readonly FakeForegroundProbe _probe = new();
    private readonly FakePrankClock _clock = new();
    private readonly FakePrankPet _pet;
    private readonly CursorGrabMachine _m;

    public CursorGrabMachineTests()
    {
        _pet = new FakePrankPet(_clock);
        _m = new CursorGrabMachine(_cur, _probe, _clock, _pet);
    }

    private CursorGrabTick OneTick(bool gate = true)
    {
        _clock.Advance(CursorGrabMachine.TickInterval);
        return _m.Tick(gate);
    }

    /// <summary>Begin plus the contact tick: the cursor is now in the mouth.</summary>
    private void BeginCarry()
    {
        Assert.Equal(CursorStartCheck.Ok, _m.Begin(Target, Work));
        Assert.True(OneTick().Active);
        Assert.True(_m.Carrying);
    }

    // ---- constants ----

    [Fact] public void PullStepIsSmallerThanHardMove() => Assert.True(CursorGrabMachine.PullStepPx < CursorGrabMachine.HardMovePx);

    [Fact] public void Constants() { Assert.Equal(16, CursorGrabMachine.HardMovePx); Assert.Equal(TimeSpan.FromSeconds(2), CursorGrabMachine.MaxDuration); }

    // ---- begin checks (unchanged gates) ----

    [Fact] public void BeginOkDoesNotMoveCursor()
    {
        Assert.Equal(CursorStartCheck.Ok, _m.Begin(Target, Work));
        Assert.True(_m.Active);
        Assert.False(_m.Carrying);
        Assert.Equal(0, _cur.SetPosCalls);
        Assert.Equal(1, _pet.ApproachCalls);
    }

    [Fact] public void BeginNotIdle()
    {
        _cur.Idle = TimeSpan.FromSeconds(9.9);
        Assert.Equal(CursorStartCheck.NotIdle, _m.Begin(Target, Work));
        Assert.False(_m.Active);
        Assert.Equal(0, _pet.ApproachCalls);
    }

    [Theory]
    [InlineData(ForegroundState.Elevated)]
    [InlineData(ForegroundState.PromptOnScreen)]
    [InlineData(ForegroundState.Unknown)]
    public void BeginForegroundUnsafe(ForegroundState s)
    {
        _probe.State = s;
        Assert.Equal(CursorStartCheck.ForegroundUnsafe, _m.Begin(Target, Work));
        Assert.Equal(0, _pet.ApproachCalls);
    }

    [Fact] public void BeginCursorOffMonitor()
    {
        _cur.Position = new PxPoint(-5, 10);
        Assert.Equal(CursorStartCheck.CursorOffMonitor, _m.Begin(Target, Work));
    }

    [Fact] public void BeginTargetOffMonitor() => Assert.Equal(CursorStartCheck.TargetOffMonitor, _m.Begin(new PxPoint(5000, 5), Work));

    [Fact] public void BeginButtonDown()
    {
        _cur.ButtonDown = true;
        Assert.Equal(CursorStartCheck.ButtonDown, _m.Begin(Target, Work));
        Assert.Equal(0, _pet.ApproachCalls);
    }

    [Fact] public void BeginWithoutAPetNeverStarts()
    {
        var m = new CursorGrabMachine(_cur, _probe, _clock);
        Assert.Equal(CursorStartCheck.NoPet, m.Begin(Target, Work));
        Assert.False(m.Active);
    }

    [Fact] public void UnreachableCursorMeansNoPrank()
    {
        _pet.Reachable = false;
        Assert.Equal(CursorStartCheck.Unreachable, _m.Begin(Target, Work));
        Assert.False(_m.Active);
        for (var i = 0; i < 30; i++) OneTick();
        Assert.Equal(0, _cur.SetPosCalls);
    }

    // ---- approach: the cursor never moves before contact ----

    [Fact] public void NoCursorMovementBeforeContact()
    {
        _pet.ReachInstantly = false;
        _pet.MouthPos = new PxPoint(20, 100); // the pet is still 80 px away
        _m.Begin(Target, Work);
        for (var i = 0; i < 100; i++)
        {
            Assert.True(OneTick().Active);
            _pet.MouthPos = new PxPoint(Math.Min(50, 20 + i), 100); // walking, but never closer than 50 px
        }
        Assert.Equal(0, _cur.SetPosCalls);
        Assert.False(_m.Carrying);
        Assert.Equal(0, _pet.CarryCalls);
    }

    [Fact] public void GrabStartsOnlyInsideTheGrabZone()
    {
        _pet.ReachInstantly = false;
        _pet.GrabRadius = 8;
        _pet.MouthPos = new PxPoint(100 - 9, 100);
        _m.Begin(Target, Work);
        OneTick();
        Assert.False(_m.Carrying); // 9 px away: outside the 8 px zone
        _pet.MouthPos = new PxPoint(100 - 9, 100 - 9);
        OneTick();
        Assert.False(_m.Carrying);
        _pet.MouthPos = new PxPoint(100 - 5, 100 + 5);
        OneTick();
        Assert.True(_m.Carrying);
        Assert.Equal(1, _pet.CarryCalls);
        Assert.Equal(0, _cur.SetPosCalls);
    }

    [Fact] public void AFastMouthThatPassesThroughTheZoneBetweenTicksStillGrabs()
    {
        _pet.ReachInstantly = false;
        _pet.MouthPos = new PxPoint(100, 140); // below the cursor, jumping up
        _m.Begin(Target, Work);
        OneTick();
        _pet.MouthPos = new PxPoint(100, 70); // 70 px in one tick: never sampled inside the zone
        OneTick();
        Assert.True(_m.Carrying);
    }

    [Fact] public void ApproachEndsWhenThePetGivesUp()
    {
        _pet.ReachInstantly = false;
        _pet.MouthPos = new PxPoint(10, 10);
        _m.Begin(Target, Work);
        OneTick();
        _pet.CurrentState = PrankPetState.Gone;
        var t = OneTick();
        Assert.Equal(CursorReleaseReason.PetGaveUp, t.Released);
        Assert.False(t.Carried);
        Assert.Equal(0, _cur.SetPosCalls);
    }

    [Fact] public void ApproachTimesOutWithoutMovingTheCursor()
    {
        _pet.ReachInstantly = false;
        _pet.MouthPos = new PxPoint(10, 10);
        _m.Begin(Target, Work);
        CursorGrabTick t = new(true, null);
        var ticks = 0;
        while (t.Active && ticks++ < 1000) t = OneTick();
        Assert.Equal(CursorReleaseReason.ApproachTimeout, t.Released);
        Assert.InRange(_clock.Elapsed.TotalSeconds, CursorGrabMachine.ApproachMax.TotalSeconds, CursorGrabMachine.ApproachMax.TotalSeconds + 0.1);
        Assert.Equal(0, _cur.SetPosCalls);
        Assert.Equal((CursorReleaseReason.ApproachTimeout, false), _pet.Ends.Single());
    }

    [Theory]
    [InlineData("small move")]
    [InlineData("hard move")]
    [InlineData("key")]
    [InlineData("button")]
    [InlineData("input tick")]
    [InlineData("gate")]
    public void AnyInputDuringTheApproachCancelsWithoutTouchingTheCursor(string what)
    {
        _pet.ReachInstantly = false;
        _pet.MouthPos = new PxPoint(10, 10);
        _m.Begin(Target, Work);
        OneTick();
        var gate = true;
        switch (what)
        {
            case "small move": _cur.Position = new PxPoint(101, 100); break; // no input tick change: the position alone counts
            case "hard move": _cur.UserMoveTo(400, 400); break;
            case "key": _cur.KeyDown = true; break;
            case "button": _cur.ButtonDown = true; break;
            case "input tick": _cur.LastInputTick++; break;
            case "gate": gate = false; break;
        }
        var t = OneTick(gate);
        Assert.False(t.Active);
        Assert.NotNull(t.Released);
        Assert.False(t.Carried);
        Assert.Equal(0, _cur.SetPosCalls);
        Assert.Single(_pet.Ends);
        Assert.False(_pet.Ends[0].Carried);
    }

    // ---- carry: the cursor follows the mouth ----

    [Fact] public void CursorFollowsTheMouthEveryTick()
    {
        _cur.Position = Target;
        BeginCarry();
        for (var i = 0; i < 20; i++)
        {
            Assert.True(OneTick().Active);
            Assert.Equal(_pet.Mouth!.Value.Point, _cur.Position);
        }
        Assert.True(_cur.Position.X > Target.X + 40); // it really travelled with the mouth
    }

    [Fact] public void TickStepsAreBoundedWhenTheMouthRunsAhead()
    {
        _cur.Position = Target;
        _pet.CarrySpeedPxPerSec = 900; // ~30 px per tick, faster than one step
        _pet.LostGrip = 1000;
        BeginCarry();
        var last = _cur.Position;
        for (var i = 0; i < 10; i++)
        {
            OneTick();
            var p = _cur.Position;
            var step = Math.Sqrt(Math.Pow(p.X - last.X, 2) + Math.Pow(p.Y - last.Y, 2));
            Assert.True(step <= CursorGrabMachine.PullStepPx, $"step {step}");
            last = p;
        }
    }

    [Fact] public void FarMouthReleasesInsteadOfTeleporting()
    {
        _cur.Position = Target;
        BeginCarry();
        _pet.CarrySpeedPxPerSec = 100_000; // the mouth jumps far away
        var calls = _cur.SetPosCalls;
        var t = OneTick();
        Assert.Equal(CursorReleaseReason.LostGrip, t.Released);
        Assert.True(t.Carried);
        Assert.Equal(calls, _cur.SetPosCalls);
        Assert.Equal(Target, _cur.Position);
    }

    [Fact] public void LetsGoWhenTheCarryWalkIsDone()
    {
        _cur.Position = Target;
        _pet.CarryDistancePx = 30;
        BeginCarry();
        CursorGrabTick t = new(true, null);
        var ticks = 0;
        while (t.Active && ticks++ < 200) t = OneTick();
        Assert.Equal(CursorReleaseReason.Dropped, t.Released);
        Assert.True(t.Carried);
        Assert.Equal(new PxPoint(Target.X + 30, Target.Y), _cur.Position); // the cursor stays where it was dropped
        Assert.Equal((CursorReleaseReason.Dropped, true), _pet.Ends.Single());
    }

    [Fact] public void PetLeavingTheCarryReleases()
    {
        BeginCarry();
        _pet.CurrentState = PrankPetState.Gone; // picked up, stunned, hidden
        Assert.Equal(CursorReleaseReason.LostGrip, OneTick().Released);
    }

    [Fact] public void CapReleasesAtTwoSecondsAfterContact()
    {
        _pet.ReachInstantly = false;
        _pet.MouthPos = new PxPoint(10, 10);
        _m.Begin(Target, Work);
        for (var i = 0; i < 90; i++) OneTick(); // ~3 s of walking: does not count toward the cap
        _pet.MouthPos = _cur.Position;
        OneTick();
        Assert.True(_m.Carrying);
        var contact = _clock.Elapsed;
        CursorGrabTick t = new(true, null);
        var ticks = 0;
        while (t.Active && ticks++ < 200) t = OneTick();
        Assert.Equal(CursorReleaseReason.Cap, t.Released);
        Assert.InRange((_clock.Elapsed - contact).TotalSeconds, 2.0, 2.05);
        Assert.False(_m.Active);
    }

    [Fact] public void SetPosCallsBoundedOverFullRun()
    {
        BeginCarry();
        for (int i = 0; i < 100; i++) OneTick();
        Assert.True(_cur.SetPosCalls <= 61);
    }

    [Fact] public void NoSetPosAfterRelease()
    {
        BeginCarry();
        OneTick();
        int calls = _cur.SetPosCalls;
        _m.Release(CursorReleaseReason.Panic);
        OneTick(); OneTick();
        Assert.Equal(calls, _cur.SetPosCalls);
        Assert.Equal((CursorReleaseReason.Panic, true), _pet.Ends.Single());
    }

    [Fact] public void HardMoveOf16Releases()
    {
        BeginCarry();
        OneTick();
        var p = _cur.Position;
        _cur.Position = new PxPoint(p.X + 16, p.Y);
        var t = OneTick();
        Assert.Equal(CursorReleaseReason.HardMove, t.Released);
    }

    [Fact] public void MoveOf15DoesNotReleaseWithoutInput()
    {
        // A 15 px offset with no input tick change and no key is our own step noise, not the user.
        BeginCarry();
        OneTick();
        var p = _cur.Position;
        _cur.Position = new PxPoint(p.X + 15, p.Y);
        Assert.True(OneTick().Active);
    }

    [Fact] public void UserMouseMoveReleases()
    {
        BeginCarry();
        OneTick();
        _cur.UserMoveTo(900, 900);
        Assert.NotNull(OneTick().Released);
    }

    [Fact] public void InputTickChangeReleasesAnyInput()
    {
        BeginCarry();
        _cur.LastInputTick++;
        Assert.Equal(CursorReleaseReason.AnyInput, OneTick().Released);
    }

    [Fact] public void KeyDownReleasesAnyInput()
    {
        BeginCarry();
        _cur.KeyDown = true;
        Assert.Equal(CursorReleaseReason.AnyInput, OneTick().Released);
    }

    [Fact] public void GateDeniedReleases()
    {
        BeginCarry();
        Assert.Equal(CursorReleaseReason.GateDenied, OneTick(false).Released);
        Assert.False(_m.Active);
    }

    [Fact] public void SetFailureReleases()
    {
        BeginCarry();
        _cur.SetPosSucceeds = false;
        Assert.Equal(CursorReleaseReason.SetFailed, OneTick().Released);
    }

    [Fact] public void ReadFailureReleases()
    {
        var m = new CursorGrabMachine(new FailingReadCursor(), _probe, _clock, _pet);
        // FailingReadCursor reads fine until armed, then fails.
        Assert.Equal(CursorStartCheck.Ok, m.Begin(Target, Work));
        _clock.Advance(CursorGrabMachine.TickInterval);
        Assert.Equal(CursorReleaseReason.ReadFailed, m.Tick(true).Released);
    }

    [Fact] public void ExplicitReleaseIsIdempotent()
    {
        _m.Begin(Target, Work);
        Assert.True(_m.Release(CursorReleaseReason.Paused));
        Assert.False(_m.Release(CursorReleaseReason.Paused));
        Assert.False(_m.Active);
        Assert.Single(_pet.Ends);
    }

    [Theory]
    [InlineData(CursorReleaseReason.Panic)]
    [InlineData(CursorReleaseReason.Paused)]
    [InlineData(CursorReleaseReason.Fullscreen)]
    [InlineData(CursorReleaseReason.Locked)]
    [InlineData(CursorReleaseReason.Hidden)]
    [InlineData(CursorReleaseReason.Disposed)]
    public void EveryStopReasonReleasesInBothPhasesWithNoFurtherSets(CursorReleaseReason reason)
    {
        foreach (var carry in new[] { false, true })
        {
            var cur = new FakeCursorPort { Position = Target, Idle = TimeSpan.FromSeconds(30) };
            var pet = new FakePrankPet(_clock);
            var m = new CursorGrabMachine(cur, _probe, _clock, pet);
            Assert.Equal(CursorStartCheck.Ok, m.Begin(Target, Work));
            if (carry) { _clock.Advance(CursorGrabMachine.TickInterval); m.Tick(true); Assert.True(m.Carrying); }
            Assert.True(m.Release(reason));
            var calls = cur.SetPosCalls;
            for (var i = 0; i < 10; i++) { _clock.Advance(CursorGrabMachine.TickInterval); m.Tick(true); }
            Assert.Equal(calls, cur.SetPosCalls);
            Assert.Equal((reason, carry), pet.Ends.Single());
        }
    }

    [Fact] public void OwnSetBumpingInputTickRunsToCapWithoutSpuriousRelease()
    {
        _cur.OwnSetBumpsInputTick = true;
        _cur.Position = new PxPoint(0, 0);
        BeginCarry();
        CursorGrabTick t = new(true, null);
        int ticks = 0;
        while (t.Active && ticks < 200) { t = OneTick(); ticks++; }
        Assert.True(_cur.SetPosCalls > 10);
        Assert.Equal(CursorReleaseReason.Cap, t.Released);
    }

    [Fact] public void RealKeyDuringOwnBumpsStillReleasesSameTick()
    {
        _cur.OwnSetBumpsInputTick = true;
        BeginCarry();
        OneTick(); OneTick();
        _cur.PressKey();
        Assert.Equal(CursorReleaseReason.AnyInput, OneTick().Released);
    }

    [Fact] public void TickWhenInactiveIsNoop()
    {
        var t = OneTick();
        Assert.False(t.Active);
        Assert.Null(t.Released);
        Assert.Equal(0, _cur.SetPosCalls);
    }

    [Fact] public void ThrowingPetNeverBlocksTheRelease()
    {
        var m = new CursorGrabMachine(_cur, _probe, _clock, new ThrowingPet());
        Assert.Equal(CursorStartCheck.Ok, m.Begin(Target, Work));
        Assert.True(m.Release(CursorReleaseReason.Panic));
        Assert.False(m.Active);
        Assert.Equal(CursorStartCheck.Ok, m.Begin(Target, Work));
        _clock.Advance(CursorGrabMachine.TickInterval);
        Assert.Equal(CursorReleaseReason.PetGaveUp, m.Tick(true).Released);
        Assert.Equal(0, _cur.SetPosCalls);
    }

    [Fact] public void TouchesIsASweptCircleTest()
    {
        Assert.True(CursorGrabMachine.Touches(new PxPoint(0, 0), new PxPoint(0, 0), new PxPoint(3, 4), 5));
        Assert.False(CursorGrabMachine.Touches(new PxPoint(0, 0), new PxPoint(0, 0), new PxPoint(3, 5), 5));
        Assert.True(CursorGrabMachine.Touches(new PxPoint(0, 100), new PxPoint(0, -100), new PxPoint(4, 0), 5));
        Assert.False(CursorGrabMachine.Touches(new PxPoint(0, 100), new PxPoint(0, 50), new PxPoint(0, 0), 5));
    }

    private sealed class ThrowingPet : IPrankPet
    {
        public bool TryApproach(PxPoint cursor) => true;
        public PrankPetState State => throw new InvalidOperationException();
        public PrankMouth? Mouth => throw new InvalidOperationException();
        public void BeginCarry() => throw new InvalidOperationException();
        public void End(CursorReleaseReason reason, bool carried) => throw new InvalidOperationException();
    }

    private sealed class FailingReadCursor : ICursorPort
    {
        private bool _armed;
        public bool TryGetPos(out PxPoint p)
        {
            p = new PxPoint(100, 100);
            if (_armed) return false;
            _armed = true;
            return true;
        }
        public bool TrySetPos(int x, int y) => true;
        public bool TryGetLastInputTick(out uint tick) { tick = 1; return true; }
        public bool TryGetIdle(out TimeSpan idle) { idle = TimeSpan.FromMinutes(1); return true; }
        public bool AnyKeyDown() => false;
        public bool PrimaryButtonDown() => false;
    }
}

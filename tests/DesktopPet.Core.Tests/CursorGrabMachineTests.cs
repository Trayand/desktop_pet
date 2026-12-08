using DesktopPet.Core.Prank;
using DesktopPet.Core.Tests.Fakes;
using Xunit;

namespace DesktopPet.Core.Tests;

public class CursorGrabMachineTests
{
    private static readonly PxRect Work = new(0, 0, 1920, 1040);
    private static readonly PxPoint Target = new(500, 500);

    private readonly FakeCursorPort _cur = new() { Position = new PxPoint(100, 100), Idle = TimeSpan.FromSeconds(30) };
    private readonly FakeForegroundProbe _probe = new();
    private readonly FakePrankClock _clock = new();
    private readonly CursorGrabMachine _m;

    public CursorGrabMachineTests() { _m = new CursorGrabMachine(_cur, _probe, _clock); }

    private void Step(int n = 1, bool gate = true)
    {
        for (int i = 0; i < n; i++) { _clock.Advance(CursorGrabMachine.TickInterval); _m.Tick(gate); }
    }

    private CursorGrabTick OneTick(bool gate = true)
    {
        _clock.Advance(CursorGrabMachine.TickInterval);
        return _m.Tick(gate);
    }

    [Fact] public void PullStepIsSmallerThanHardMove() => Assert.True(CursorGrabMachine.PullStepPx < CursorGrabMachine.HardMovePx);

    [Fact] public void Constants() { Assert.Equal(16, CursorGrabMachine.HardMovePx); Assert.Equal(TimeSpan.FromSeconds(2), CursorGrabMachine.MaxDuration); }

    [Fact] public void BeginOkDoesNotMoveCursor()
    {
        Assert.Equal(CursorStartCheck.Ok, _m.Begin(Target, Work));
        Assert.True(_m.Active);
        Assert.Equal(0, _cur.SetPosCalls);
    }

    [Fact] public void BeginNotIdle()
    {
        _cur.Idle = TimeSpan.FromSeconds(9.9);
        Assert.Equal(CursorStartCheck.NotIdle, _m.Begin(Target, Work));
        Assert.False(_m.Active);
    }

    [Theory]
    [InlineData(ForegroundState.Elevated)]
    [InlineData(ForegroundState.PromptOnScreen)]
    [InlineData(ForegroundState.Unknown)]
    public void BeginForegroundUnsafe(ForegroundState s)
    {
        _probe.State = s;
        Assert.Equal(CursorStartCheck.ForegroundUnsafe, _m.Begin(Target, Work));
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
    }

    [Fact] public void TickPullsSixPxTowardTarget()
    {
        _cur.Position = new PxPoint(100, 500);
        _m.Begin(Target, Work);
        var t = OneTick();
        Assert.True(t.Active);
        Assert.Equal(new PxPoint(106, 500), _cur.Position);
    }

    [Fact] public void LandsExactlyOnTargetAndHolds()
    {
        _cur.Position = new PxPoint(490, 500);
        _m.Begin(Target, Work);
        OneTick(); OneTick();
        Assert.Equal(Target, _cur.Position);
        Assert.True(_m.Active);
    }

    [Fact] public void CapReleasesAtTwoSeconds()
    {
        _m.Begin(Target, Work);
        CursorGrabTick t = new(true, null);
        int ticks = 0;
        while (t.Active && ticks < 200) { t = OneTick(); ticks++; }
        Assert.Equal(CursorReleaseReason.Cap, t.Released);
        Assert.False(_m.Active);
    }

    [Fact] public void SetPosCallsBoundedOverFullRun()
    {
        _cur.Position = new PxPoint(0, 0);
        _m.Begin(new PxPoint(1900, 1000), Work);
        for (int i = 0; i < 100; i++) OneTick();
        Assert.True(_cur.SetPosCalls <= 61);
    }

    [Fact] public void NoSetPosAfterRelease()
    {
        _m.Begin(Target, Work);
        OneTick();
        int calls = _cur.SetPosCalls;
        _m.Release(CursorReleaseReason.Panic);
        OneTick(); OneTick();
        Assert.Equal(calls, _cur.SetPosCalls);
    }

    [Fact] public void HardMoveOf16Releases()
    {
        _m.Begin(Target, Work);
        OneTick();
        var p = _cur.Position;
        _cur.Position = new PxPoint(p.X + 16, p.Y);
        var t = OneTick();
        Assert.Equal(CursorReleaseReason.HardMove, t.Released);
    }

    [Fact] public void MoveOf15DoesNotRelease()
    {
        _m.Begin(Target, Work);
        OneTick();
        var p = _cur.Position;
        _cur.Position = new PxPoint(p.X + 15, p.Y);
        Assert.True(OneTick().Active);
    }

    [Fact] public void UserMouseMoveReleases()
    {
        _m.Begin(Target, Work);
        OneTick();
        _cur.UserMoveTo(900, 900);
        Assert.NotNull(OneTick().Released);
    }

    [Fact] public void InputTickChangeReleasesAnyInput()
    {
        _m.Begin(Target, Work);
        _cur.LastInputTick++;
        Assert.Equal(CursorReleaseReason.AnyInput, OneTick().Released);
    }

    [Fact] public void KeyDownReleasesAnyInput()
    {
        _m.Begin(Target, Work);
        _cur.KeyDown = true;
        Assert.Equal(CursorReleaseReason.AnyInput, OneTick().Released);
    }

    [Fact] public void GateDeniedReleases()
    {
        _m.Begin(Target, Work);
        Assert.Equal(CursorReleaseReason.GateDenied, OneTick(false).Released);
        Assert.False(_m.Active);
    }

    [Fact] public void SetFailureReleases()
    {
        _m.Begin(Target, Work);
        _cur.SetPosSucceeds = false;
        Assert.Equal(CursorReleaseReason.SetFailed, OneTick().Released);
    }

    [Fact] public void ReadFailureReleases()
    {
        var m = new CursorGrabMachine(new FailingReadCursor(), _probe, _clock);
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
    }

    [Fact] public void OwnSetBumpingInputTickRunsToCapWithoutSpuriousRelease()
    {
        _cur.OwnSetBumpsInputTick = true;
        _cur.Position = new PxPoint(0, 0);
        _m.Begin(new PxPoint(1900, 1000), Work);
        CursorGrabTick t = new(true, null);
        int ticks = 0;
        while (t.Active && ticks < 200) { t = OneTick(); ticks++; }
        Assert.Equal(CursorReleaseReason.Cap, t.Released);
    }

    [Fact] public void RealKeyDuringOwnBumpsStillReleasesSameTick()
    {
        _cur.OwnSetBumpsInputTick = true;
        _m.Begin(Target, Work);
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

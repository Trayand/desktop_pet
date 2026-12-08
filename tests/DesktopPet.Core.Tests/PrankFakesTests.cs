using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PrankFakesTests
{
    private static string H(string n) => IconNameHash.Compute(n);

    private static FakeDesktopShell Shell()
    {
        var s = new FakeDesktopShell();
        s.Icons.Add(new IconSnapshot(H("a"), 10, 10, true));
        s.Icons.Add(new IconSnapshot(H("b"), 100, 10, false));
        return s;
    }

    private static WindowCandidate Win(long h, bool elevated = false) =>
        new(h, 42, new PxRect(0, 0, 100, 50), "Cls", new PxRect(0, 0, 1000, 800),
            true, false, false, false, false, true, false, elevated, false);

    [Fact]
    public void Shell_ReadsDoNotWrite()
    {
        var s = Shell();
        s.ReadSnapshot().Ok.ShouldBeTrue();
        s.ReadPosition(H("a")).Position.ShouldBe(new PxPoint(10, 10));
        s.WriteCount.ShouldBe(0);
        s.ReadCount.ShouldBe(2);
    }

    [Fact]
    public void Shell_ScriptedFailureIsReturned()
    {
        var s = Shell();
        s.ReadFailure = ShellFailure.Timeout;
        var r = s.ReadSnapshot();
        r.Ok.ShouldBeFalse();
        r.Failure.ShouldBe(ShellFailure.Timeout);
    }

    [Fact]
    public void Shell_MoveUpdatesPositionAndRecordsPurpose()
    {
        var s = Shell();
        var w = s.MoveIcon(H("a"), 50, 60, MovePurpose.Restore);
        w.Ok.ShouldBeTrue();
        w.ReadBack.ShouldBe(new PxPoint(50, 60));
        s.LastPurpose.ShouldBe(MovePurpose.Restore);
        s.ReadPosition(H("a")).Position.ShouldBe(new PxPoint(50, 60));
    }

    [Fact]
    public void Shell_AutoRevertAfterWritesSnapsBack()
    {
        var s = Shell();
        s.AutoRevertAfterWrites = 1;
        var w = s.MoveIcon(H("a"), 50, 60, MovePurpose.Apply);
        w.ReadBack.ShouldBe(new PxPoint(10, 10));
    }

    [Fact]
    public void Shell_FailNextWriteIsOneShot()
    {
        var s = Shell();
        s.NextWriteFailure = ShellFailure.DeadObject;
        s.MoveIcon(H("a"), 1, 1, MovePurpose.Apply).Failure.ShouldBe(ShellFailure.DeadObject);
        s.MoveIcon(H("a"), 1, 1, MovePurpose.Apply).Ok.ShouldBeTrue();
    }

    [Fact]
    public void Shell_CallsLogHoldsMethodNamesOnly()
    {
        var s = Shell();
        s.ReadSnapshot();
        s.MoveIcon(H("a"), 123, 456, MovePurpose.Apply);
        s.Calls.ShouldBe(new[] { "ReadSnapshot", "MoveIcon" });
    }

    [Fact]
    public void Window_SetPositionMovesWithoutResizing()
    {
        var m = new FakeWindowMover();
        m.Candidates.Add(Win(1));
        var r = m.SetPosition(1, 20, 30, MovePurpose.Apply);
        r.Ok.ShouldBeTrue();
        r.ReadBack.ShouldBe(new PxRect(20, 30, 120, 80));
    }

    [Fact]
    public void Window_ElevatedIsDeniedAndMissingReported()
    {
        var m = new FakeWindowMover();
        m.Candidates.Add(Win(1, elevated: true));
        m.SetPosition(1, 0, 0, MovePurpose.Apply).Failure.ShouldBe(WindowMoveFailure.Denied);
        m.SetPosition(99, 0, 0, MovePurpose.Apply).Failure.ShouldBe(WindowMoveFailure.Missing);
    }

    [Fact]
    public void Window_ExternalMoveIsVisibleToTryGetRect()
    {
        var m = new FakeWindowMover();
        m.Candidates.Add(Win(1));
        m.ExternalMove(1, 500, 400);
        m.TryGetRect(1, out var rect).ShouldBeTrue();
        rect.ShouldBe(new PxRect(500, 400, 600, 450));
    }

    [Fact]
    public void Cursor_UserMoveAndKeyAdvanceInputTick()
    {
        var c = new FakeCursorPort();
        c.TryGetLastInputTick(out var t0);
        c.UserMoveTo(5, 5);
        c.TryGetLastInputTick(out var t1);
        t1.ShouldBeGreaterThan(t0);
        c.PressKey();
        c.AnyKeyDown().ShouldBeTrue();
        c.TryGetLastInputTick(out var t2);
        t2.ShouldBeGreaterThan(t1);
    }

    [Fact]
    public void Cursor_OwnSetBumpsInputTickOnlyWhenScripted()
    {
        var c = new FakeCursorPort();
        c.TryGetLastInputTick(out var a);
        c.TrySetPos(1, 1).ShouldBeTrue();
        c.TryGetLastInputTick(out var b);
        b.ShouldBe(a);
        c.OwnSetBumpsInputTick = true;
        c.TrySetPos(2, 2);
        c.TryGetLastInputTick(out var d);
        d.ShouldBeGreaterThan(b);
        c.SetPosCalls.ShouldBe(2);
    }

    [Fact]
    public void Cursor_SetPosFailureDoesNotMove()
    {
        var c = new FakeCursorPort { Position = new PxPoint(3, 3), SetPosSucceeds = false };
        c.TrySetPos(9, 9).ShouldBeFalse();
        c.TryGetPos(out var p);
        p.ShouldBe(new PxPoint(3, 3));
    }

    [Fact]
    public void ClockAndForeground_AreSettable()
    {
        var clock = new FakePrankClock();
        clock.Advance(TimeSpan.FromSeconds(2));
        clock.Elapsed.ShouldBe(TimeSpan.FromSeconds(2));
        var f = new FakeForegroundProbe();
        f.Probe().ShouldBe(ForegroundState.Safe);
        f.State = ForegroundState.PromptOnScreen;
        f.Probe().ShouldBe(ForegroundState.PromptOnScreen);
    }
}

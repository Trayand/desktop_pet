using DesktopPet.Core.Prank;
using Xunit;

namespace DesktopPet.Core.Tests;

public class WindowNudgeTests
{
    private static readonly PxRect Work = new(0, 0, 1920, 1040);
    private static readonly HashSet<long> None = new();
    private const int Own = 99;

    private static WindowCandidate Win(Func<WindowCandidate, WindowCandidate>? f = null, long hwnd = 1)
    {
        var c = new WindowCandidate(hwnd, 5, new PxRect(200, 150, 1000, 750), "Notepad", Work,
            Visible: true, Minimized: false, Maximized: false, Cloaked: false, ToolWindow: false,
            HasCaption: true, HasOwner: false, Elevated: false, Fullscreen: false);
        return f is null ? c : f(c);
    }

    private static EligibilityResult Check(Func<WindowCandidate, WindowCandidate> f) =>
        WindowEligibility.Check(Win(f), Own, None);

    [Fact] public void OrdinaryWindowPasses() => Assert.Equal(EligibilityResult.Ok, WindowEligibility.Check(Win(), Own, None));
    [Fact] public void NotVisible() => Assert.Equal(EligibilityResult.NotVisible, Check(c => c with { Visible = false }));
    [Fact] public void Minimized() => Assert.Equal(EligibilityResult.Minimized, Check(c => c with { Minimized = true }));
    [Fact] public void Maximized() => Assert.Equal(EligibilityResult.Maximized, Check(c => c with { Maximized = true }));
    [Fact] public void Cloaked() => Assert.Equal(EligibilityResult.Cloaked, Check(c => c with { Cloaked = true }));
    [Fact] public void ToolWindow() => Assert.Equal(EligibilityResult.ToolWindow, Check(c => c with { ToolWindow = true }));
    [Fact] public void NoCaption() => Assert.Equal(EligibilityResult.NoCaption, Check(c => c with { HasCaption = false }));
    [Fact] public void HasOwner() => Assert.Equal(EligibilityResult.HasOwner, Check(c => c with { HasOwner = true }));
    [Fact] public void OwnPid() => Assert.Equal(EligibilityResult.OwnProcess, Check(c => c with { Pid = Own }));
    [Fact] public void Elevated() => Assert.Equal(EligibilityResult.Elevated, Check(c => c with { Elevated = true }));
    [Fact] public void Fullscreen() => Assert.Equal(EligibilityResult.Fullscreen, Check(c => c with { Fullscreen = true }));
    [Fact] public void TooNarrow() => Assert.Equal(EligibilityResult.TooSmall, Check(c => c with { Rect = new PxRect(200, 150, 499, 750) }));
    [Fact] public void TooShort() => Assert.Equal(EligibilityResult.TooSmall, Check(c => c with { Rect = new PxRect(200, 150, 1000, 349) }));
    [Fact] public void ExactMinSizeAllowed() => Assert.Equal(EligibilityResult.Ok, Check(c => c with { Rect = new PxRect(200, 150, 500, 350) }));
    [Fact] public void SessionIneligible() =>
        Assert.Equal(EligibilityResult.SessionIneligible, WindowEligibility.Check(Win(), Own, new HashSet<long> { 1 }));

    [Theory]
    [InlineData("Shell_TrayWnd")]
    [InlineData("Shell_SecondaryTrayWnd")]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    [InlineData("NotifyIconOverflowWindow")]
    [InlineData("Windows.UI.Core.CoreWindow")]
    [InlineData("ApplicationFrameWindow")]
    [InlineData("Credential Dialog Xaml Host")]
    [InlineData("XamlExplorerHostIslandWindow")]
    [InlineData("progman")]
    public void DeniedClasses(string cls) => Assert.Equal(EligibilityResult.DeniedClass, Check(c => c with { ClassName = cls }));

    [Fact] public void SnappedTwoEdges() =>
        Assert.Equal(EligibilityResult.Snapped, Check(c => c with { Rect = new PxRect(0, 0, 960, 600) }));
    [Fact] public void SnappedHalfWidthTouchingSide() =>
        Assert.Equal(EligibilityResult.Snapped, Check(c => c with { Rect = new PxRect(960, 100, 1920, 600) }));
    [Fact] public void SnappedHalfWidthWithSlack() =>
        Assert.Equal(EligibilityResult.Snapped, Check(c => c with { Rect = new PxRect(1, 100, 960, 600) }));
    [Fact] public void OutsideWork() =>
        Assert.Equal(EligibilityResult.OutsideWork, Check(c => c with { Rect = new PxRect(-100, 150, 700, 750) }));
    [Fact] public void NudgeWouldLeaveWork() =>
        Assert.Equal(EligibilityResult.OutsideWork, Check(c => c with { Rect = new PxRect(3, 150, 803, 750) }));

    [Fact] public void PickEmptyIsNull() => Assert.Null(WindowEligibility.Pick(Array.Empty<WindowCandidate>(), Own, None, new Random(1)));
    [Fact] public void PickAllIneligibleIsNull() =>
        Assert.Null(WindowEligibility.Pick(new[] { Win(c => c with { Minimized = true }) }, Own, None, new Random(1)));
    [Fact] public void PickDeterministicForSeed()
    {
        var list = new[] { Win(null, 1), Win(null, 2), Win(null, 3), Win(c => c with { Maximized = true }, 4) };
        var a = WindowEligibility.Pick(list, Own, None, new Random(7));
        var b = WindowEligibility.Pick(list, Own, None, new Random(7));
        Assert.NotNull(a);
        Assert.Equal(a!.Hwnd, b!.Hwnd);
        Assert.NotEqual(4, a.Hwnd);
    }

    // ---- run ----

    private static WindowNudgeRun NewRun(out PxRect orig)
    {
        var w = Win();
        orig = w.Rect;
        return new WindowNudgeRun(w);
    }

    [Fact] public void Amplitude() => Assert.Equal(12, WindowEligibility.Amplitude);

    [Fact] public void FullSequenceCompletesExactly()
    {
        var run = NewRun(out var o);
        TimeSpan total = TimeSpan.Zero;

        var c = run.Start(o);
        Assert.Equal(NudgeAction.Move, c.Action);
        Assert.Equal((o.Left + WindowEligibility.Amplitude, o.Top), (c.X, c.Y));
        c = run.AfterWrite(o.Offset(WindowEligibility.Amplitude, 0));
        Assert.Equal(NudgeAction.Wait, c.Action);
        total += c.WaitFor!.Value;

        c = run.Due(total, o.Offset(WindowEligibility.Amplitude, 0));
        Assert.Equal((o.Left - WindowEligibility.Amplitude, o.Top), (c.X, c.Y));
        c = run.AfterWrite(o.Offset(-WindowEligibility.Amplitude, 0));
        Assert.Equal(NudgeAction.Wait, c.Action);
        total += c.WaitFor!.Value;

        c = run.Due(total, o.Offset(-WindowEligibility.Amplitude, 0));
        Assert.Equal(NudgeAction.Move, c.Action);
        Assert.Equal((o.Left, o.Top), (c.X, c.Y));
        c = run.AfterWrite(o);
        Assert.Equal(NudgeAction.Done, c.Action);
        Assert.Equal(NudgeEnd.Completed, c.End);
        Assert.True(total <= TimeSpan.FromSeconds(0.6));
    }

    [Fact] public void StartWithMovedWindowIsUserMoved()
    {
        var run = NewRun(out var o);
        var c = run.Start(o.Offset(1, 0));
        Assert.Equal(NudgeAction.Done, c.Action);
        Assert.Equal(NudgeEnd.UserMoved, c.End);
    }

    [Fact] public void DueWithUserMovedLeavesWindowAlone()
    {
        var run = NewRun(out var o);
        run.Start(o);
        run.AfterWrite(o.Offset(WindowEligibility.Amplitude, 0));
        var c = run.Due(TimeSpan.FromMilliseconds(200), o.Offset(30, 10));
        Assert.Equal(NudgeAction.Done, c.Action);
        Assert.Equal(NudgeEnd.UserMoved, c.End);
    }

    [Fact] public void DueOffByOnePxIsUserMoved()
    {
        var run = NewRun(out var o);
        run.Start(o);
        run.AfterWrite(o.Offset(WindowEligibility.Amplitude, 0));
        Assert.Equal(NudgeEnd.UserMoved, run.Due(TimeSpan.Zero, o.Offset(5, 0)).End);
    }

    [Fact] public void DueWithMissingWindow()
    {
        var run = NewRun(out var o);
        run.Start(o);
        run.AfterWrite(o.Offset(WindowEligibility.Amplitude, 0));
        var c = run.Due(TimeSpan.Zero, null);
        Assert.Equal(NudgeEnd.Missing, c.End);
    }

    [Fact] public void IntermediateWithinToleranceAccepted()
    {
        var run = NewRun(out var o);
        run.Start(o);
        var c = run.AfterWrite(o.Offset(WindowEligibility.Amplitude + 2, 0));
        Assert.Equal(NudgeAction.Wait, c.Action);
    }

    [Fact] public void IntermediateOffByThreeRestoresAtOnce()
    {
        var run = NewRun(out var o);
        run.Start(o);
        var c = run.AfterWrite(o.Offset(WindowEligibility.Amplitude + 3, 0));
        Assert.Equal(NudgeAction.Move, c.Action);
        Assert.Equal((o.Left, o.Top), (c.X, c.Y));
        Assert.Equal(NudgeEnd.VerifyFailed, c.End);
        var d = run.AfterWrite(o);
        Assert.Equal(NudgeAction.Done, d.Action);
        Assert.Equal(NudgeEnd.VerifyFailed, d.End);
    }

    [Fact] public void FailedRestoreAfterVerifyFailureReportsRestoreFailed()
    {
        var run = NewRun(out var o);
        run.Start(o);
        run.AfterWrite(o.Offset(9, 0));
        Assert.Equal(NudgeEnd.RestoreFailed, run.AfterWrite(o.Offset(1, 0)).End);
    }

    [Fact] public void FinalStepOffByOneIsRestoreFailed()
    {
        var run = NewRun(out var o);
        run.Start(o);
        run.AfterWrite(o.Offset(WindowEligibility.Amplitude, 0));
        run.Due(TimeSpan.Zero, o.Offset(WindowEligibility.Amplitude, 0));
        run.AfterWrite(o.Offset(-WindowEligibility.Amplitude, 0));
        run.Due(TimeSpan.Zero, o.Offset(-WindowEligibility.Amplitude, 0));
        var c = run.AfterWrite(o.Offset(1, 0));
        Assert.Equal(NudgeEnd.RestoreFailed, c.End);
    }

    [Fact] public void NullReadBackOnIntermediateIsMissing()
    {
        var run = NewRun(out var o);
        run.Start(o);
        Assert.Equal(NudgeEnd.Missing, run.AfterWrite(null).End);
    }

    [Fact] public void MovesNeverChangeSize()
    {
        // The run only emits X/Y; verify the expected written rects keep the original size.
        var run = NewRun(out var o);
        run.Start(o);
        Assert.Equal(o.Width, run.LastWritten.Width);
        Assert.Equal(o.Height, run.LastWritten.Height);
    }

    [Fact] public void OriginalIsCapturedFromTarget()
    {
        var run = NewRun(out var o);
        Assert.Equal(o, run.Original);
    }
}

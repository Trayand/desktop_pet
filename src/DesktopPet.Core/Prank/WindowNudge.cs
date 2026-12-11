namespace DesktopPet.Core.Prank;

public enum EligibilityResult
{
    Ok, NotVisible, Minimized, Maximized, Cloaked, ToolWindow, NoCaption, HasOwner,
    DeniedClass, OwnProcess, Elevated, Fullscreen, TooSmall, Snapped, OutsideWork, SessionIneligible
}

/// <summary>Which windows the nudge prank may touch (D-05, D-12). Pure.</summary>
public static class WindowEligibility
{
    /// <summary>12 px (was 4, too small to notice; owner report 2026-12-11). Still well inside the work area check below.</summary>
    public const int Amplitude = 12;
    public const int MinWidth = 300;
    public const int MinHeight = 200;
    private const int EdgeSlackPx = 2;

    private static readonly string[] DeniedClasses =
    {
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "NotifyIconOverflowWindow",
        "Windows.UI.Core.CoreWindow", "ApplicationFrameWindow", "Credential Dialog Xaml Host",
        "XamlExplorerHostIslandWindow",
    };

    public static EligibilityResult Check(WindowCandidate c, int ownPid, ISet<long> ineligible)
    {
        if (ineligible.Contains(c.Hwnd)) return EligibilityResult.SessionIneligible;
        if (!c.Visible) return EligibilityResult.NotVisible;
        if (c.Minimized) return EligibilityResult.Minimized;
        if (c.Maximized) return EligibilityResult.Maximized;
        if (c.Cloaked) return EligibilityResult.Cloaked;
        if (c.ToolWindow) return EligibilityResult.ToolWindow;
        if (!c.HasCaption) return EligibilityResult.NoCaption;
        if (c.HasOwner) return EligibilityResult.HasOwner;
        foreach (var d in DeniedClasses)
            if (string.Equals(c.ClassName, d, StringComparison.OrdinalIgnoreCase)) return EligibilityResult.DeniedClass;
        if (c.Pid == ownPid) return EligibilityResult.OwnProcess;
        if (c.Elevated) return EligibilityResult.Elevated;
        if (c.Fullscreen) return EligibilityResult.Fullscreen;
        if (c.Rect.Width < MinWidth || c.Rect.Height < MinHeight) return EligibilityResult.TooSmall;
        if (IsSnapped(c.Rect, c.MonitorWork)) return EligibilityResult.Snapped;
        if (!c.MonitorWork.Contains(c.Rect)
            || !c.MonitorWork.Contains(c.Rect.Offset(Amplitude, 0))
            || !c.MonitorWork.Contains(c.Rect.Offset(-Amplitude, 0)))
            return EligibilityResult.OutsideWork;
        return EligibilityResult.Ok;
    }

    public static WindowCandidate? Pick(IReadOnlyList<WindowCandidate> list, int ownPid, ISet<long> ineligible, Random rng)
    {
        var ok = new List<WindowCandidate>();
        foreach (var c in list)
            if (Check(c, ownPid, ineligible) == EligibilityResult.Ok) ok.Add(c);
        return ok.Count == 0 ? null : ok[rng.Next(ok.Count)];
    }

    /// <summary>Counts of the reasons candidates were refused, e.g. "Maximized x3, Snapped x1" (diagnostics; no titles).</summary>
    public static string Tally(IReadOnlyList<WindowCandidate> list, int ownPid, ISet<long> ineligible)
    {
        if (list.Count == 0) return "no windows";
        return string.Join(", ", list.Select(c => Check(c, ownPid, ineligible))
            .GroupBy(r => r).OrderByDescending(g => g.Count()).Select(g => g.Key + " x" + g.Count()));
    }

    /// <summary>Heuristic snap detection. UNVERIFIED (T-16).</summary>
    private static bool IsSnapped(PxRect r, PxRect w)
    {
        bool left = Math.Abs(r.Left - w.Left) <= EdgeSlackPx;
        bool right = Math.Abs(r.Right - w.Right) <= EdgeSlackPx;
        bool top = Math.Abs(r.Top - w.Top) <= EdgeSlackPx;
        bool bottom = Math.Abs(r.Bottom - w.Bottom) <= EdgeSlackPx;
        int touched = (left ? 1 : 0) + (right ? 1 : 0) + (top ? 1 : 0) + (bottom ? 1 : 0);
        if (touched >= 2) return true;
        bool half = Math.Abs(r.Width - w.Width / 2) <= EdgeSlackPx;
        return half && (left || right);
    }
}

public enum NudgeEnd { Completed, UserMoved, Missing, VerifyFailed, RestoreFailed }

public enum NudgeAction { Move, Wait, Done }

public sealed record NudgeCommand(NudgeAction Action, int X, int Y, NudgeEnd? End, TimeSpan? WaitFor);

/// <summary>
/// One window nudge: +4, -4, original (x only). Pure: the runner supplies observations and
/// executes the Move commands. Sizes are never changed. The final step requires an exact
/// read-back; a window the user moved in between is left alone (user wins).
/// </summary>
public sealed class WindowNudgeRun
{
    public static readonly TimeSpan StepInterval = TimeSpan.FromMilliseconds(200);
    public const int VerifyTolerancePx = 2;

    private enum Stage { New, Plus, Minus, Final, Aborting, Finished }

    private Stage _stage = Stage.New;
    private bool _waitingWrite;
    private NudgeEnd _abortEnd;

    public WindowNudgeRun(WindowCandidate target)
    {
        Target = target;
        Original = target.Rect;
        LastWritten = Original;
    }

    public WindowCandidate Target { get; }
    public PxRect Original { get; }
    public PxRect LastWritten { get; private set; }

    public NudgeCommand Start(PxRect observed)
    {
        if (_stage != Stage.New) return Done(NudgeEnd.UserMoved);
        if (observed != Original) return Done(NudgeEnd.UserMoved);
        return MoveTo(Stage.Plus, Original.Offset(WindowEligibility.Amplitude, 0));
    }

    public NudgeCommand AfterWrite(PxRect? readBack)
    {
        if (!_waitingWrite) return Done(NudgeEnd.UserMoved);
        _waitingWrite = false;

        if (_stage == Stage.Aborting)
            return Done(readBack == Original ? _abortEnd : NudgeEnd.RestoreFailed);
        if (_stage == Stage.Final)
            return Done(readBack == Original ? NudgeEnd.Completed : NudgeEnd.RestoreFailed);

        if (readBack is not { } rb) return Done(NudgeEnd.Missing);
        if (!Within(rb, LastWritten))
        {
            _abortEnd = NudgeEnd.VerifyFailed;
            return MoveTo(Stage.Aborting, Original, NudgeEnd.VerifyFailed);
        }
        LastWritten = rb;
        return new NudgeCommand(NudgeAction.Wait, 0, 0, null, StepInterval);
    }

    public NudgeCommand Due(TimeSpan now, PxRect? observed)
    {
        if (_stage is Stage.New or Stage.Aborting or Stage.Finished || _waitingWrite)
            return Done(NudgeEnd.UserMoved);
        if (observed is not { } o) return Done(NudgeEnd.Missing);
        if (o != LastWritten) return Done(NudgeEnd.UserMoved);

        return _stage switch
        {
            Stage.Plus => MoveTo(Stage.Minus, Original.Offset(-WindowEligibility.Amplitude, 0)),
            Stage.Minus => MoveTo(Stage.Final, Original),
            _ => Done(NudgeEnd.UserMoved),
        };
    }

    private NudgeCommand MoveTo(Stage next, PxRect rect, NudgeEnd? end = null)
    {
        _stage = next;
        _waitingWrite = true;
        if (next != Stage.Aborting) LastWritten = rect;
        return new NudgeCommand(NudgeAction.Move, rect.Left, rect.Top, end, null);
    }

    private NudgeCommand Done(NudgeEnd end)
    {
        _stage = Stage.Finished;
        _waitingWrite = false;
        return new NudgeCommand(NudgeAction.Done, 0, 0, end, null);
    }

    private static bool Within(PxRect a, PxRect b) =>
        Math.Abs(a.Left - b.Left) <= VerifyTolerancePx && Math.Abs(a.Top - b.Top) <= VerifyTolerancePx
        && Math.Abs(a.Right - b.Right) <= VerifyTolerancePx && Math.Abs(a.Bottom - b.Bottom) <= VerifyTolerancePx;
}

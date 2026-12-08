using DesktopPet.Core.Shell;

namespace DesktopPet.Core.Prank;

/// <summary>Monotonic prank time source; never wall-clock.</summary>
public interface IPrankClock
{
    TimeSpan Elapsed { get; }
}

public enum ForegroundState { Safe, Elevated, PromptOnScreen, Unknown }

/// <summary>
/// Anything other than Safe blocks cursor and window pranks. A failed or denied probe
/// is reported as Elevated or Unknown (D-12).
/// </summary>
public interface IForegroundProbe
{
    ForegroundState Probe();
}

/// <summary>A top-level window a prank may consider. ClassName is a window CLASS name only; titles are never carried (D-17).</summary>
public sealed record WindowCandidate(
    long Hwnd,
    int Pid,
    PxRect Rect,
    string ClassName,
    PxRect MonitorWork,
    bool Visible,
    bool Minimized,
    bool Maximized,
    bool Cloaked,
    bool ToolWindow,
    bool HasCaption,
    bool HasOwner,
    bool Elevated,
    bool Fullscreen);

public enum WindowMoveFailure { None, Missing, Denied, Refused }

public sealed record WindowMoveResult(WindowMoveFailure Failure, PxRect? ReadBack)
{
    public bool Ok => Failure == WindowMoveFailure.None && ReadBack is not null;
}

public interface IWindowMover
{
    IReadOnlyList<WindowCandidate> EnumerateCandidates();
    bool TryGetRect(long hwnd, out PxRect rect);
    bool TryGetPid(long hwnd, out int pid);

    /// <summary>Moves only. Must never resize, restack or activate the window (D-05).</summary>
    WindowMoveResult SetPosition(long hwnd, int x, int y, MovePurpose purpose);
}

/// <summary>
/// Cursor access. The port deliberately has no cursor-confinement member; release of a
/// cursor grab is by query only (D-04, D-17).
/// </summary>
public interface ICursorPort
{
    bool TryGetPos(out PxPoint p);
    bool TrySetPos(int x, int y);
    bool TryGetLastInputTick(out uint tick);
    bool TryGetIdle(out TimeSpan idle);
    bool AnyKeyDown();
    bool PrimaryButtonDown();
}

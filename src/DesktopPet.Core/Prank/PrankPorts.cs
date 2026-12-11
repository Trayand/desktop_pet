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

/// <summary>The pet's mouth as presented this tick (physical px), with the grab zone and the lost-grip distance around it.</summary>
public readonly record struct PrankMouth(PxPoint Point, int GrabRadiusPx, int LostGripPx);

/// <summary>Where the pet is in the cursor prank, as the cursor machine sees it.</summary>
public enum PrankPetState
{
    /// <summary>Not in the prank (gave up, was picked up, hidden, removed): the machine ends the prank.</summary>
    Gone,
    /// <summary>Walking (or jumping) to the cursor; the cursor is never moved in this state.</summary>
    Approaching,
    /// <summary>Carrying the cursor in its mouth.</summary>
    Carrying,
    /// <summary>The carry walk is over: the pet lets go.</summary>
    Done,
}

/// <summary>
/// The pet side of the cursor prank. The pet first goes to the cursor; only when the cursor is inside its mouth grab zone does
/// the machine start moving the cursor, and then only to the mouth. Members must be cheap; the machine guards every call.
/// </summary>
public interface IPrankPet
{
    /// <summary>Starts the walk (or jump) to the cursor. False when the pet cannot reach it from where it is: no prank.</summary>
    bool TryApproach(PxPoint cursor);

    PrankPetState State { get; }

    /// <summary>The mouth now; null when unknown (no frame shown, hidden).</summary>
    PrankMouth? Mouth { get; }

    /// <summary>Contact: the pet walks away carrying the cursor.</summary>
    void BeginCarry();

    /// <summary>The prank is over (any reason). <paramref name="carried"/> is true when the cursor was in the pet's mouth.</summary>
    void End(CursorReleaseReason reason, bool carried);
}

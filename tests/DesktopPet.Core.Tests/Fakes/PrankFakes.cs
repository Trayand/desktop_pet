using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;

namespace DesktopPet.Core.Tests.Fakes;

/// <summary>Scriptable in-memory desktop. Never touches the real shell (D-14/D-16).</summary>
public sealed class FakeDesktopShell : IDesktopShellReader, IDesktopIconWriter
{
    public List<IconSnapshot> Icons { get; } = new();
    public bool AutoArrange { get; set; }
    public bool? SnapToGrid { get; set; } = false;
    public bool IconsHidden { get; set; }
    public int SpacingX { get; set; } = 75;
    public int SpacingY { get; set; } = 75;

    /// <summary>When not None, every read returns this failure (NotReady, DeadObject, Timeout, Abandoned...).</summary>
    public ShellFailure ReadFailure { get; set; } = ShellFailure.None;
    public ShellFailure NextWriteFailure { get; set; } = ShellFailure.None;

    /// <summary>After this many writes the written icon snaps back to its previous spot (null = never).</summary>
    public int? AutoRevertAfterWrites { get; set; }

    public int ReadCount { get; private set; }
    public int WriteCount { get; private set; }
    public int InvalidateCount { get; private set; }
    public MovePurpose? LastPurpose { get; private set; }

    /// <summary>Method names only; never coordinates or names.</summary>
    public List<string> Calls { get; } = new();

    public ShellReadResult ReadSnapshot()
    {
        ReadCount++;
        Calls.Add(nameof(ReadSnapshot));
        if (ReadFailure != ShellFailure.None) return new ShellReadResult(ReadFailure, null);
        var snap = DesktopSnapshot.Create(Icons.ToArray(), SpacingX, SpacingY, 75, 75, 32, AutoArrange, SnapToGrid, IconsHidden);
        return new ShellReadResult(ShellFailure.None, snap);
    }

    public ShellPositionResult ReadPosition(string nameHash)
    {
        ReadCount++;
        Calls.Add(nameof(ReadPosition));
        if (ReadFailure != ShellFailure.None) return new ShellPositionResult(ReadFailure, null);
        var i = Icons.FindIndex(x => x.NameHash == nameHash);
        return i < 0
            ? new ShellPositionResult(ShellFailure.Refused, null)
            : new ShellPositionResult(ShellFailure.None, new PxPoint(Icons[i].X, Icons[i].Y));
    }

    public void Invalidate()
    {
        InvalidateCount++;
        Calls.Add(nameof(Invalidate));
    }

    public ShellWriteResult MoveIcon(string nameHash, int x, int y, MovePurpose purpose)
    {
        WriteCount++;
        LastPurpose = purpose;
        Calls.Add(nameof(MoveIcon));
        if (NextWriteFailure != ShellFailure.None)
        {
            var f = NextWriteFailure;
            NextWriteFailure = ShellFailure.None;
            return new ShellWriteResult(f, null);
        }
        var i = Icons.FindIndex(a => a.NameHash == nameHash);
        if (i < 0) return new ShellWriteResult(ShellFailure.Refused, null);
        var old = Icons[i];
        Icons[i] = old with { X = x, Y = y };
        if (AutoRevertAfterWrites is { } n && WriteCount >= n)
        {
            Icons[i] = old;
            AutoRevertAfterWrites = null;
        }
        return new ShellWriteResult(ShellFailure.None, new PxPoint(Icons[i].X, Icons[i].Y));
    }
}

/// <summary>Scriptable window set. SetPosition only moves (D-05).</summary>
public sealed class FakeWindowMover : IWindowMover
{
    public List<WindowCandidate> Candidates { get; } = new();
    public HashSet<long> DeniedHwnds { get; } = new();
    public int SetPositionCalls { get; private set; }

    public IReadOnlyList<WindowCandidate> EnumerateCandidates() => Candidates.ToArray();

    public bool TryGetRect(long hwnd, out PxRect rect)
    {
        var c = Candidates.Find(w => w.Hwnd == hwnd);
        rect = c?.Rect ?? default;
        return c is not null;
    }

    public bool TryGetPid(long hwnd, out int pid)
    {
        var c = Candidates.Find(w => w.Hwnd == hwnd);
        pid = c?.Pid ?? 0;
        return c is not null;
    }

    public WindowMoveResult SetPosition(long hwnd, int x, int y, MovePurpose purpose)
    {
        SetPositionCalls++;
        var i = Candidates.FindIndex(w => w.Hwnd == hwnd);
        if (i < 0) return new WindowMoveResult(WindowMoveFailure.Missing, null);
        if (DeniedHwnds.Contains(hwnd) || Candidates[i].Elevated) return new WindowMoveResult(WindowMoveFailure.Denied, null);
        var r = Candidates[i].Rect;
        var moved = PxRect.FromTopLeft(new PxPoint(x, y), r.Width, r.Height);
        Candidates[i] = Candidates[i] with { Rect = moved };
        return new WindowMoveResult(WindowMoveFailure.None, moved);
    }

    /// <summary>Simulates the user dragging the window.</summary>
    public void ExternalMove(long hwnd, int x, int y)
    {
        var i = Candidates.FindIndex(w => w.Hwnd == hwnd);
        var r = Candidates[i].Rect;
        Candidates[i] = Candidates[i] with { Rect = PxRect.FromTopLeft(new PxPoint(x, y), r.Width, r.Height) };
    }
}

/// <summary>Scriptable cursor and input state.</summary>
public sealed class FakeCursorPort : ICursorPort
{
    public PxPoint Position { get; set; }
    public bool SetPosSucceeds { get; set; } = true;
    public bool KeyDown { get; set; }
    public bool ButtonDown { get; set; }
    public TimeSpan Idle { get; set; } = TimeSpan.Zero;
    public uint LastInputTick { get; set; } = 1000;

    /// <summary>Models spike risk A9: our own cursor set bumps the last-input tick.</summary>
    public bool OwnSetBumpsInputTick { get; set; }
    public int SetPosCalls { get; private set; }

    public bool TryGetPos(out PxPoint p) { p = Position; return true; }

    public bool TrySetPos(int x, int y)
    {
        SetPosCalls++;
        if (!SetPosSucceeds) return false;
        Position = new PxPoint(x, y);
        if (OwnSetBumpsInputTick) LastInputTick++;
        return true;
    }

    public bool TryGetLastInputTick(out uint tick) { tick = LastInputTick; return true; }
    public bool TryGetIdle(out TimeSpan idle) { idle = Idle; return true; }
    public bool AnyKeyDown() => KeyDown;
    public bool PrimaryButtonDown() => ButtonDown;

    /// <summary>The user moves the mouse: position changes and the input tick advances.</summary>
    public void UserMoveTo(int x, int y)
    {
        Position = new PxPoint(x, y);
        LastInputTick++;
        Idle = TimeSpan.Zero;
    }

    public void PressKey()
    {
        KeyDown = true;
        LastInputTick++;
        Idle = TimeSpan.Zero;
    }
}

public sealed class FakePrankClock : IPrankClock
{
    public TimeSpan Elapsed { get; private set; }
    public void Advance(TimeSpan by) => Elapsed += by;
}

public sealed class FakeForegroundProbe : IForegroundProbe
{
    public ForegroundState State { get; set; } = ForegroundState.Safe;
    public ForegroundState Probe() => State;
}

/// <summary>
/// Scriptable pet for the cursor prank. By default it reaches the cursor at once (mouth on the cursor) and, once carrying,
/// moves its mouth right at <see cref="CarrySpeedPxPerSec"/> from the clock; it finishes after <see cref="CarryDistancePx"/>.
/// </summary>
public sealed class FakePrankPet : IPrankPet
{
    private readonly FakePrankClock _clock;
    private TimeSpan _carryAt;
    private PxPoint _carryFrom;

    public FakePrankPet(FakePrankClock clock) => _clock = clock;

    public bool Reachable { get; set; } = true;
    public bool ReachInstantly { get; set; } = true;
    public double CarrySpeedPxPerSec { get; set; } = 90;
    public double CarryDistancePx { get; set; } = 10_000;
    public int GrabRadius { get; set; } = 8;
    public int LostGrip { get; set; } = 96;

    /// <summary>The mouth while not carrying (set by a test to walk the mouth to the cursor).</summary>
    public PxPoint? MouthPos { get; set; }

    public PrankPetState CurrentState { get; set; } = PrankPetState.Gone;
    public int ApproachCalls { get; private set; }
    public int CarryCalls { get; private set; }
    public List<(CursorReleaseReason Reason, bool Carried)> Ends { get; } = new();

    public bool TryApproach(PxPoint cursor)
    {
        ApproachCalls++;
        if (!Reachable) return false;
        CurrentState = PrankPetState.Approaching;
        if (ReachInstantly) MouthPos = cursor;
        return true;
    }

    public PrankPetState State => CurrentState;

    public PrankMouth? Mouth
    {
        get
        {
            if (MouthPos is not { } m) return null;
            if (CurrentState == PrankPetState.Carrying)
            {
                var d = Math.Min(CarryDistancePx, CarrySpeedPxPerSec * (_clock.Elapsed - _carryAt).TotalSeconds);
                if (d >= CarryDistancePx) CurrentState = PrankPetState.Done;
                m = new PxPoint(_carryFrom.X + (int)Math.Round(d), _carryFrom.Y);
            }
            return new PrankMouth(m, GrabRadius, LostGrip);
        }
    }

    public void BeginCarry()
    {
        CarryCalls++;
        CurrentState = PrankPetState.Carrying;
        _carryAt = _clock.Elapsed;
        _carryFrom = MouthPos ?? default;
    }

    public void End(CursorReleaseReason reason, bool carried)
    {
        Ends.Add((reason, carried));
        CurrentState = PrankPetState.Gone;
    }
}

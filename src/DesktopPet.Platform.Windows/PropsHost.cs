using System.Diagnostics;
using DesktopPet.Core;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Persistence;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Owns the house and bowl PropWindows (D-11): placement, persistence and the targets the pet walks to.
/// Saved coordinates are feet-centre X and feet Y in physical virtual-screen pixels. UI thread only; no timers.
/// </summary>
public sealed class PropsHost : IDisposable
{
    private sealed class PropState
    {
        public PropState(PropKind kind, PropWindow window)
        {
            Kind = kind;
            Window = window;
        }

        public PropKind Kind { get; }
        public PropWindow Window { get; }
        public bool Placed;
        public double Cx;
        public double FeetY;
        public long? SurfaceId;
        public int Size;
        public int BodyWidth;
        public bool Flag; // bowl full / house occupied
        public HouseGuest Guest; // who sleeps in the house (doorway head)
        public readonly FullscreenGate Gate = new();
        public readonly DragTracker Tracker = new();
        public bool Dragging;
        public bool Gliding;
        public Stopwatch? GlideClock;
        public PxPoint GlideFrom;
        public PxPoint GlideTo;
        public PropSupport GlideSupport;
    }

    private readonly PropState _house;
    private readonly PropState _bowl;
    private WorldGeometry _world = WorldGeometry.FromWorkAreas(Array.Empty<PxRect>());
    private IReadOnlyList<MonitorInfo> _monitors = Array.Empty<MonitorInfo>();
    private bool _initialized;
    private bool _disposed;
    private bool _concealed;
    private int _userScalePercent = 100;

    public PropsHost()
    {
        _house = new PropState(PropKind.House, PropWindow.Create(PropKind.House));
        _bowl = new PropState(PropKind.Bowl, PropWindow.Create(PropKind.Bowl));
        Wire(_house);
        Wire(_bowl);
    }

    public event Action? BowlClicked;
    public event Action? HouseClicked;
    public event Action? Changed;

    private void Wire(PropState p)
    {
        p.Window.LeftButtonDown += c => Guard(() => PointerDown(p, c));
        p.Window.MouseMoved += c => Guard(() => PointerMove(p, c));
        p.Window.LeftButtonUp += c => Guard(() => PointerUp(p, c));
    }

    // A handler exception must never reach the WndProc.
    private static void Guard(Action a)
    {
        try { a(); }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "PropsHost handler failed", ex); }
    }

    internal void PointerDown(PropKind kind, PxPoint c) => PointerDown(StateOf(kind), c);
    internal void PointerMove(PropKind kind, PxPoint c) => PointerMove(StateOf(kind), c);
    internal void PointerUp(PropKind kind, PxPoint c) => PointerUp(StateOf(kind), c);
    private PropState StateOf(PropKind kind) => kind == PropKind.House ? _house : _bowl;

    private void PointerDown(PropState p, PxPoint cursor)
    {
        if (_disposed || _concealed || !p.Placed || p.Gate.IsHidden) return;
        p.Gliding = false; // grabbing a gliding prop takes over from the glide
        p.Tracker.Down(cursor, TopLeftOf(p));
    }

    private void PointerMove(PropState p, PxPoint cursor)
    {
        if (_disposed || _concealed || !p.Tracker.IsPressed) return;
        var u = p.Tracker.Move(cursor);
        if (!u.IsDragging) return;
        p.Dragging = true;
        p.Window.Present(FrameFor(p), u.TopLeft);
    }

    private void PointerUp(PropState p, PxPoint cursor)
    {
        if (_disposed || _concealed || !p.Tracker.IsPressed) return;
        var r = p.Tracker.Up(cursor);
        p.Dragging = false;
        if (!r.WasDrag)
        {
            if (p.Kind == PropKind.Bowl) BowlClicked?.Invoke();
            else HouseClicked?.Invoke();
            return;
        }

        var cx = r.TopLeft.X + p.Size / 2.0;
        var feet = r.TopLeft.Y + (double)FrameFor(p).Height;
        var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors,
            new PxPoint((int)Math.Round(cx, MidpointRounding.AwayFromZero), (int)Math.Round(feet - p.Size / 2.0, MidpointRounding.AwayFromZero)));
        if (mon is not null)
        {
            p.Size = ScalePolicy.WindowSize(mon.Dpi, _userScalePercent);
            p.BodyWidth = BodyWidthFor(p);
        }
        Apply(p, PropPlacement.Snap(_world, cx, feet, p.BodyWidth, p.Size));
        Draw(p);
        Changed?.Invoke();
    }

    internal int PropSize(PropKind kind) => kind == PropKind.House ? _house.Size : _bowl.Size;

    internal PropWindow WindowOf(PropKind kind) => kind == PropKind.House ? _house.Window : _bowl.Window;

    public PropTarget? FoodTarget =>
        !_disposed && _bowl.Placed && _bowl.Flag && IsShown(_bowl) ? ToTarget(_bowl) : null;

    /// <summary>The bowl's spot whether or not it holds food (a hungry pet waits there).</summary>
    public PropTarget? BowlSpot =>
        !_disposed && _bowl.Placed && IsShown(_bowl) ? ToTarget(_bowl) : null;

    public PropTarget? HomeTarget =>
        !_disposed && _house.Placed && IsShown(_house) ? ToTarget(_house) : null;

    // The one place a prop's resting support becomes a PropTarget.
    private static PropTarget ToTarget(PropState p) => new(p.Cx, p.FeetY, p.SurfaceId);

    private bool IsShown(PropState p) => p.Window.IsVisible;

    private bool _showHouse = true, _showBowl = true;

    // 0.4.0 balloon house: while a pet sleeps inside, the house hangs above its spot. The spot itself (Cx, FeetY,
    // and so the pets' target) stays on the ground.
    private readonly BalloonLift _lift = new();
    private readonly Stopwatch _liftClock = Stopwatch.StartNew();
    private bool _balloons, _liftPending;

    private bool Flying(PropState p) =>
        p.Kind == PropKind.House && (_lift.At(_liftClock.Elapsed) > 0 || _lift.IsMoving(_liftClock.Elapsed));

    /// <summary>The "Balloon house" setting.</summary>
    public void SetBalloons(bool on)
    {
        if (_disposed || _balloons == on) return;
        _balloons = on;
        UpdateLift();
    }

    private void UpdateLift()
    {
        _lift.SetUp(_balloons && _house.Flag, _liftClock.Elapsed);
        if (_lift.IsMoving(_liftClock.Elapsed)) _liftPending = true;
    }

    /// <summary>0.3.1: a hidden bowl still appears while it holds food, so "Feed the pet" keeps working.</summary>
    private bool Wanted(PropState p) => p.Kind == PropKind.House ? _showHouse : _showBowl || p.Flag;

    /// <summary>The "Show the house" and "Show the food bowl" settings. A hidden prop gives the pets no target.</summary>
    public void SetWanted(bool house, bool bowl)
    {
        if (_disposed) return;
        _showHouse = house;
        _showBowl = bowl;
        SyncWanted(_house);
        SyncWanted(_bowl);
    }

    private void SyncWanted(PropState p)
    {
        if (!p.Placed) return;
        var show = Wanted(p) && !_concealed && !p.Gate.IsHidden;
        if (show == IsShown(p)) return;
        if (!show) CancelMotion(p);
        p.Window.SetVisible(show);
        if (show) Draw(p);
    }

    public void Initialize(PetStateFile state, WorldGeometry world, IReadOnlyList<MonitorInfo> monitors,
        double petCx, double petFeetY)
    {
        if (_disposed) return;
        _world = world;
        _monitors = monitors;
        _initialized = true;

        PlaceInitial(_house, state.HouseX, state.HouseY, petCx, petFeetY);
        PlaceInitial(_bowl, state.BowlX, state.BowlY, petCx, petFeetY);
        if (_concealed || !Wanted(_house)) _house.Window.SetVisible(false);
        if (_concealed || !Wanted(_bowl)) _bowl.Window.SetVisible(false);
        Draw(_house);
        Draw(_bowl);
    }

    private void PlaceInitial(PropState p, int? savedX, int? savedY, double petCx, double petFeetY)
    {
        var primary = _monitors.FirstOrDefault(m => m.IsPrimary) ?? (_monitors.Count > 0 ? _monitors[0] : null);

        if (savedX is { } sx && savedY is { } sy)
        {
            // Saved values are already feet-centre coordinates: find the monitor, then validate with Snap.
            var mon = MonitorLayoutMath.FindMonitorForAnchor(_monitors, new PxPoint(sx, sy - 1));
            if (mon is not null)
            {
                p.Size = ScalePolicy.WindowSize(mon.Dpi, _userScalePercent);
                p.BodyWidth = BodyWidthFor(p);
                Apply(p, PropPlacement.Snap(_world, sx, sy, p.BodyWidth, p.Size));
                return;
            }
        }

        var dpi = primary?.Dpi ?? 96;
        p.Size = ScalePolicy.WindowSize(dpi, _userScalePercent);
        p.BodyWidth = BodyWidthFor(p);
        Apply(p, PropPlacement.FirstRun(p.Kind, _world, petCx, petFeetY, ScalePolicy.EffectiveScale(dpi, _userScalePercent), p.BodyWidth, p.Size));
    }

    private static void Apply(PropState p, PropSupport s)
    {
        p.Cx = s.Cx;
        p.FeetY = s.FeetY;
        p.SurfaceId = s.SurfaceId;
        p.Placed = true;
    }

    private FrameBuffer FrameFor(PropState p) =>
        Flying(p) ? PropSprites.BalloonHouse(p.Size, p.Flag, p.Guest) : GroundFrame(p);

    private static FrameBuffer GroundFrame(PropState p) =>
        p.Kind == PropKind.House ? PropSprites.House(p.Size, p.Flag, p.Guest) : PropSprites.Bowl(p.Size, p.Flag);

    private static int BodyWidthFor(PropState p)
    {
        var w = GroundFrame(p).OpaqueBounds.Width;
        return w <= 0 ? p.Size : Math.Clamp(w, Math.Min(8, p.Size), p.Size);
    }

    private PxPoint TopLeftOf(PropState p)
    {
        var y = p.FeetY - p.Size;
        if (Flying(p))
        {
            var top = MonitorOf(p)?.Bounds.Top ?? 0;
            y = p.FeetY - 2 * p.Size - BalloonLift.Altitude(_lift.At(_liftClock.Elapsed), p.Size, p.FeetY, top);
        }
        return new((int)Math.Round(p.Cx - p.Size / 2.0, MidpointRounding.AwayFromZero),
            (int)Math.Round(y, MidpointRounding.AwayFromZero));
    }

    private void Draw(PropState p)
    {
        if (!p.Placed) return;
        p.Window.Present(FrameFor(p), TopLeftOf(p));
    }

    private MonitorInfo? MonitorOf(PropState p) =>
        MonitorLayoutMath.FindMonitorForAnchor(_monitors,
            new PxPoint((int)Math.Round(p.Cx, MidpointRounding.AwayFromZero),
                (int)Math.Round(p.FeetY - p.Size / 2.0, MidpointRounding.AwayFromZero)));

    public bool IsConcealed => _concealed;

    /// <summary>Panic or user hide (D-04): hides both props and keeps them hidden until un-concealed (D-21).</summary>
    public void SetConcealed(bool concealed)
    {
        if (_disposed || _concealed == concealed) return;
        _concealed = concealed;
        foreach (var p in new[] { _house, _bowl })
        {
            if (!p.Placed) continue;
            if (concealed)
            {
                CancelMotion(p);
                p.Window.SetVisible(false);
            }
            else if (!p.Gate.IsHidden && Wanted(p))
            {
                p.Window.SetVisible(true);
                Draw(p);
            }
        }
    }

    /// <summary>User scale (D-09): resizes placed props now and on every later Refresh.</summary>
    public void SetUserScalePercent(int percent)
    {
        if (_disposed) return;
        var n = ScalePolicy.NormalizeUserPercent(percent);
        if (n == _userScalePercent) return;
        _userScalePercent = n;
        foreach (var p in new[] { _house, _bowl })
        {
            if (!p.Placed) continue;
            var mon = MonitorOf(p) ?? _monitors.FirstOrDefault(m => m.IsPrimary) ?? (_monitors.Count > 0 ? _monitors[0] : null);
            p.Size = ScalePolicy.WindowSize(mon?.Dpi ?? 96, _userScalePercent);
            p.BodyWidth = BodyWidthFor(p);
            if (!p.Dragging && !p.Gliding) Draw(p);
        }
    }

    public void SetBowlFull(bool full)
    {
        if (_disposed || _bowl.Flag == full) return;
        _bowl.Flag = full;
        SyncWanted(_bowl);
        if (_initialized && !_concealed && IsShown(_bowl)) Draw(_bowl);
    }

    public void SetHouseOccupied(bool occupied, HouseGuest guest = HouseGuest.Cat)
    {
        if (!occupied) guest = HouseGuest.Cat;
        if (_disposed || (_house.Flag == occupied && _house.Guest == guest)) return;
        _house.Flag = occupied;
        _house.Guest = guest;
        UpdateLift();
        if (_initialized && IsShown(_house)) Draw(_house);
    }

    /// <summary>Fills only the four prop coordinates; the needs tracker owns the bowl food fields.</summary>
    public PetStateFile WriteTo(PetStateFile s)
    {
        if (_disposed || !_house.Placed || !_bowl.Placed) return s;
        return s with
        {
            HouseX = (int)Math.Round(_house.Cx, MidpointRounding.AwayFromZero),
            HouseY = (int)Math.Round(_house.FeetY, MidpointRounding.AwayFromZero),
            BowlX = (int)Math.Round(_bowl.Cx, MidpointRounding.AwayFromZero),
            BowlY = (int)Math.Round(_bowl.FeetY, MidpointRounding.AwayFromZero),
        };
    }

    /// <summary>Re-resolves each prop's monitor and size; re-presents when the size changed.</summary>
    public void Refresh(WorldGeometry world, IReadOnlyList<MonitorInfo> monitors, IReadOnlySet<int> fullscreenMonitors)
    {
        if (_disposed || !_initialized) return;
        _world = world;
        _monitors = monitors;
        RefreshProp(_house, fullscreenMonitors);
        RefreshProp(_bowl, fullscreenMonitors);
    }

    private void RefreshProp(PropState p, IReadOnlySet<int> fullscreenMonitors)
    {
        if (!p.Placed) return;
        var name = p.Kind == PropKind.House ? "house" : "bowl";
        var hide = PropFullscreen.ShouldHide(fullscreenMonitors, _monitors, p.Cx, p.FeetY, p.Size);
        switch (p.Gate.Update(hide))
        {
            case GateTransition.Hide:
                CancelMotion(p);
                p.Window.SetVisible(false);
                LocalLog.Default.Write("INFO", $"Prop hide: {name} monitor {MonitorOf(p)?.Index ?? -1}");
                break;
            case GateTransition.Show:
                if (!_concealed && Wanted(p)) p.Window.SetVisible(true);
                Draw(p);
                LocalLog.Default.Write("INFO", $"Prop show: {name}");
                break;
        }
        if (p.Gate.IsHidden || _concealed || !Wanted(p)) return;

        var mon = MonitorOf(p);
        if (mon is not null)
        {
            var size = ScalePolicy.WindowSize(mon.Dpi, _userScalePercent);
            if (size != p.Size)
            {
                p.Size = size;
                p.BodyWidth = BodyWidthFor(p);
                if (!p.Dragging && !p.Gliding) Draw(p);
            }
        }
        if (p.Dragging || p.Gliding) return;

        var here = new PropSupport(p.Cx, p.FeetY, p.SurfaceId);
        if (PropPlacement.IsOrphaned(_world, here))
        {
            StartGlide(p, PropPlacement.GlideTarget(_world, here, p.BodyWidth, p.Size));
        }
        else if (!_world.CoversBody(p.Cx, p.FeetY, p.BodyWidth, p.Size))
        {
            var snapped = PropPlacement.Snap(_world, p.Cx, p.FeetY, p.BodyWidth, p.Size);
            if (snapped.Cx != p.Cx || snapped.FeetY != p.FeetY || snapped.SurfaceId != p.SurfaceId)
            {
                Apply(p, snapped);
                Draw(p);
                Changed?.Invoke();
            }
        }
    }

    private static void CancelMotion(PropState p)
    {
        if (p.Gliding)
        {
            p.Gliding = false;
            p.Cx = p.GlideSupport.Cx;
            p.FeetY = p.GlideSupport.FeetY;
            p.SurfaceId = p.GlideSupport.SurfaceId;
        }
        if (p.Tracker.IsPressed) p.Tracker.Up(default);
        p.Dragging = false;
    }

    private void StartGlide(PropState p, PropSupport target)
    {
        p.GlideFrom = TopLeftOf(p);
        var old = new PropSupport(p.Cx, p.FeetY, p.SurfaceId);
        Apply(p, target);
        p.GlideTo = TopLeftOf(p);
        p.GlideSupport = target;
        Apply(p, old); // the prop keeps its old support until the glide lands
        p.GlideClock = Stopwatch.StartNew();
        p.Gliding = true;
    }

    /// <summary>True only while a glide runs or a drag is in progress on a visible prop.</summary>
    public bool IsAnimating => !_disposed &&
        (((_house.Gliding || _house.Dragging || _liftPending) && !_house.Gate.IsHidden) ||
         ((_bowl.Gliding || _bowl.Dragging) && !_bowl.Gate.IsHidden));

    /// <summary>Advances any running glide; driven by the controller tick (no timer here).</summary>
    public void Step()
    {
        if (_disposed) return;
        StepLift();
        StepProp(_house);
        StepProp(_bowl);
    }

    // Draws each step of a rise or a landing, including the last one.
    private void StepLift()
    {
        if (!_liftPending || _house.Gate.IsHidden) return;
        _liftPending = _lift.IsMoving(_liftClock.Elapsed);
        if (_initialized && !_house.Dragging && !_house.Gliding && IsShown(_house)) Draw(_house);
    }

    private void StepProp(PropState p)
    {
        if (!p.Gliding || p.Gate.IsHidden) return;
        var elapsed = p.GlideClock!.Elapsed;
        var pos = SnapGlide.PositionAt(p.GlideFrom, p.GlideTo, elapsed);
        p.Window.Present(FrameFor(p), pos);
        if (elapsed < SnapGlide.Duration) return;
        p.Gliding = false;
        Apply(p, p.GlideSupport);
        Draw(p);
        Changed?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _house.Window.Dispose();
        _bowl.Window.Dispose();
    }
}

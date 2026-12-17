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
        // ADR 0015: a dropped balloon house lands like a plain one and keeps whatever balloons it has.
        if (InFlightCycle(p)) _flight.Dropped(p.Cx, p.FeetY, _flightClock.Elapsed);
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

    // ADR 0015 balloon house: the house floats and drifts on its balloons; a pet coming close pops them and it drops;
    // they regrow one by one and it lifts again. The house's spot (Cx, FeetY, SurfaceId, and so the pets' target and the
    // saved position) is always on the ground: under the floating house, or where it stands. The flight holds where it
    // is drawn. No timer: Step (the controller tick) advances it, and IsAnimating is true only while it moves.
    private readonly BalloonFlight _flight = new(new BalloonDriftPlanner(new Random()));
    private readonly Stopwatch _flightClock = Stopwatch.StartNew();
    private bool _balloons;
    private IReadOnlyList<BalloonPet> _pets = Array.Empty<BalloonPet>();
    private readonly List<BalloonPet> _petsHere = new();

    /// <summary>The balloons burst (a pet came close or went in). Never raised by turning the setting off.</summary>
    public event Action? BalloonsPopped;

    /// <summary>True while the "Balloon house" setting is on.</summary>
    public bool BalloonsOn => _balloons;

    internal BalloonPhase BalloonPhase => _flight.Phase;
    internal int BalloonCount => _flight.Balloons;

    private bool InFlightCycle(PropState p) => p.Kind == PropKind.House && _flight.Phase != BalloonPhase.Off;

    private bool Airborne(PropState p) => p.Kind == PropKind.House && _flight.Airborne;

    /// <summary>The "Balloon house" setting. Off ends the cycle: a flying house lands quietly where it floats.</summary>
    public void SetBalloons(bool on)
    {
        if (_disposed || _balloons == on) return;
        _balloons = on;
        if (!_initialized || !_house.Placed) return;
        if (on)
        {
            _flight.Enable(_house.Cx, _house.FeetY, _flightClock.Elapsed);
            if (IsShown(_house) && !_house.Dragging && !_house.Gliding) Draw(_house);
            return;
        }
        var wasUp = _flight.Airborne;
        var from = HouseOnlyTopLeft();
        _flight.Disable();
        if (_house.Dragging || _house.Gliding) return;
        if (wasUp && IsShown(_house))
        {
            // The ground spot is already under it; glide the plain house down to it.
            StartLanding(from);
            return;
        }
        if (IsShown(_house)) Draw(_house);
    }

    // Top-left of the house part alone (no balloons) where it is drawn now.
    private PxPoint HouseOnlyTopLeft()
    {
        double cx = _house.Cx, feet = _house.FeetY;
        if (_flight.Airborne) { cx = _flight.Cx; feet = _flight.FeetY; }
        return new((int)Math.Round(cx - _house.Size / 2.0, MidpointRounding.AwayFromZero),
            (int)Math.Round(feet - _house.Size, MidpointRounding.AwayFromZero));
    }

    private void StartLanding(PxPoint from)
    {
        _house.GlideFrom = from;
        _house.GlideTo = TopLeftOf(_house);
        _house.GlideSupport = new PropSupport(_house.Cx, _house.FeetY, _house.SurfaceId);
        _house.GlideClock = Stopwatch.StartNew();
        _house.Gliding = true;
    }

    /// <summary>Where the pets are this tick (the controller rebuilds the list before Step). Only read on the UI thread.</summary>
    public void NotePets(IReadOnlyList<BalloonPet> pets)
    {
        if (_disposed) return;
        _pets = pets;
    }

    // The surface under a point of the house: where it lands, and where pets walk to while it floats.
    private PropSupport GroundUnder(double cx, double feetY) =>
        PropPlacement.Snap(_world, cx, feetY, _house.BodyWidth, _house.Size);

    private bool FlightCanStep =>
        _flight.Phase != BalloonPhase.Off && _initialized && _house.Placed && !_concealed && IsShown(_house)
        && !_house.Gate.IsHidden && !_house.Tracker.IsPressed && !_house.Dragging && !_house.Gliding;

    // One flight step: pops, glides, falls, regrows and lifts; draws only when the flight asks for it.
    private void StepFlight()
    {
        if (!FlightCanStep || MonitorOf(_house) is not { } mon) return;
        var now = _flightClock.Elapsed;
        if (_flight.Phase == BalloonPhase.Falling)
            Apply(_house, GroundUnder(_flight.Cx, _flight.FeetY)); // the world may change during the fall
        _petsHere.Clear();
        foreach (var pet in _pets) // only pets on the house's monitor count
            if (pet.Cx >= mon.Bounds.Left && pet.Cx < mon.Bounds.Right && pet.CenterY >= mon.Bounds.Top && pet.CenterY < mon.Bounds.Bottom)
                _petsHere.Add(pet);
        var ev = _flight.Step(now, new BalloonContext(mon.WorkArea, _house.Size, _house.Cx, _house.FeetY, _house.Flag, _petsHere));
        if ((ev & BalloonEvents.Popped) != 0)
        {
            if (_flight.Airborne) Apply(_house, GroundUnder(_flight.Cx, _flight.FeetY));
            BalloonsPopped?.Invoke();
        }
        if ((ev & BalloonEvents.MovedSpot) != 0) Apply(_house, GroundUnder(_flight.TargetCx, _flight.TargetFeetY));
        if ((ev & BalloonEvents.Redraw) != 0) Draw(_house);
        if ((ev & BalloonEvents.Landed) != 0) Changed?.Invoke();
    }

    // Hidden mid-motion: finish the motion now (a fall lands on the surface below it).
    private void SettleFlight()
    {
        if (!_flight.NeedsFrames) return;
        var g = _flight.Phase is BalloonPhase.Popped or BalloonPhase.Falling
            ? GroundUnder(_flight.Cx, _flight.FeetY)
            : new PropSupport(_house.Cx, _house.FeetY, _house.SurfaceId);
        Apply(_house, g);
        _flight.Settle(g.Cx, g.FeetY, _flightClock.Elapsed);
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
        if (_balloons) _flight.Enable(_house.Cx, _house.FeetY, _flightClock.Elapsed); // it lifts at the first step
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

    private FrameBuffer FrameFor(PropState p)
    {
        if (!InFlightCycle(p)) return GroundFrame(p);
        return _flight.Phase switch
        {
            BalloonPhase.Popped => PropSprites.BalloonPop(p.Size),
            BalloonPhase.Falling => PropSprites.BalloonHouse(p.Size, p.Flag, p.Guest, 0),
            _ => PropSprites.BalloonHouse(p.Size, p.Flag, p.Guest, _flight.Balloons),
        };
    }

    private static FrameBuffer GroundFrame(PropState p) =>
        p.Kind == PropKind.House ? PropSprites.House(p.Size, p.Flag, p.Guest) : PropSprites.Bowl(p.Size, p.Flag);

    private static int BodyWidthFor(PropState p)
    {
        var w = GroundFrame(p).OpaqueBounds.Width;
        return w <= 0 ? p.Size : Math.Clamp(w, Math.Min(8, p.Size), p.Size);
    }

    private PxPoint TopLeftOf(PropState p)
    {
        double cx = p.Cx, feet = p.FeetY;
        if (Airborne(p)) { cx = _flight.Cx; feet = _flight.FeetY; } // the spot stays on the ground below it
        var y = feet - (InFlightCycle(p) ? 2 * p.Size : p.Size); // balloon frames are two houses tall, house at the bottom
        return new((int)Math.Round(cx - p.Size / 2.0, MidpointRounding.AwayFromZero),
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
        // ADR 0015: a pet went in (any path): a flying house pops and is on the ground at once, never drawn flying
        // with a pet inside. A grounded house stays down while it is occupied (BalloonContext.Occupied).
        if (occupied && Airborne(_house))
        {
            if (_flight.PopAndLand(_house.Cx, _house.FeetY, _flightClock.Elapsed)) BalloonsPopped?.Invoke();
        }
        if (_initialized && IsShown(_house) && !_house.Dragging && !_house.Gliding) Draw(_house);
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

        if (Airborne(p))
        {
            // ADR 0015: nothing holds a flying house up, so only its ground spot (the pets' target) follows the world.
            var under = GroundUnder(_flight.TargetCx, _flight.TargetFeetY);
            if (under.Cx != p.Cx || under.FeetY != p.FeetY || under.SurfaceId != p.SurfaceId) Apply(p, under);
            return;
        }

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

    private void CancelMotion(PropState p)
    {
        if (p.Kind == PropKind.House) SettleFlight();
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

    /// <summary>True only while a glide runs, a drag is in progress, or the balloon house glides, pops, falls or lifts on
    /// a visible prop. A resting or regrowing balloon house is not animating (no frames, no wakeups).</summary>
    public bool IsAnimating => !_disposed &&
        (((_house.Gliding || _house.Dragging || (_flight.NeedsFrames && FlightCanStep)) && !_house.Gate.IsHidden) ||
         ((_bowl.Gliding || _bowl.Dragging) && !_bowl.Gate.IsHidden));

    /// <summary>Advances any running glide and the balloon house; driven by the controller tick (no timer here).</summary>
    public void Step()
    {
        if (_disposed) return;
        StepFlight();
        StepProp(_house);
        StepProp(_bowl);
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

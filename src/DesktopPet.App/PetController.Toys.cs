using System.Diagnostics;
using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Settings;
using DesktopPet.Core.Toys;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>
/// Toys (0.3.0): the tray's Throw a ball, Laser pointer, Give a treat and Put toys away. The game rules are pure Core classes
/// (<see cref="ToyBall"/>, <see cref="FetchGame"/>, <see cref="LaserPointer"/>, <see cref="LaserChase"/>, <see cref="TreatJar"/>,
/// <see cref="TreatDrop"/>); this file owns the toy windows, turns the rules into pet orders once per tick and applies the gates.
/// <para>
/// No timer, thread or wake of its own: everything rides the existing tick. With no toy out <see cref="TickToys"/> returns at
/// once and nothing keeps the loop awake (idle CPU stays near zero); while a toy is out the loop runs at the moving frame rate
/// (<see cref="ToysNeedFrames"/> joins the props' "moving" input). Toys hide while paused and on a fullscreen monitor; the panic
/// hotkey (and Hide pet) put them all away. While any toy is out pranks and the work-watch peek and reading nap wait, and
/// <see cref="ToysActive"/> tells pet-to-pet play to stand aside. The cursor is only ever read (the laser dot follows it, a
/// fetched ball comes back to it), never moved, and the laser can never start the cursor prank (pranks wait while it is on).
/// </para>
/// </summary>
public sealed partial class PetController
{
    private ToyBall? _ball;
    private ToyWindow? _ballWin;
    private readonly FetchGame _fetch = new();
    private readonly DragTracker _ballDrag = new();
    private readonly ThrowEstimator _ballThrow = new(Stopwatch.Frequency);
    private readonly List<FetchOrder> _fetchOrders = new();
    private readonly List<FetchPet> _fetchPets = new();

    private readonly LaserPointer _laser = new();
    private ToyWindow? _laserWin;
    private readonly Dictionary<int, TimeSpan> _laserPounceAt = new();

    private readonly TreatJar _treatJar = new();
    private readonly List<(TreatDrop Drop, ToyWindow Win)> _treats = new();

    private readonly HashSet<int> _toyPlayers = new();   // pets given a toy order on the last tick
    private readonly HashSet<int> _toyOrdered = new();   // pets given one this tick
    private TimeSpan? _toyLastTick;
    private bool _toysHidden;

    /// <summary>True while any toy is out: the ball, the laser dot or a falling treat.</summary>
    private bool ToysOut => _ball is not null || _laser.IsOn || _treats.Count > 0;

    /// <summary>
    /// True while any toy is out. Pet-to-pet play stands aside while this is set (wired at merge time); pranks and the work-watch
    /// peek and reading nap already wait on it.
    /// </summary>
    public bool ToysActive => !_disposed && ToysOut;

    /// <summary>The tray check mark on "Laser pointer".</summary>
    public bool LaserOn => !_disposed && _laser.IsOn;

    /// <summary>The hourly treat allowance is used up ("Give a treat (full for now)", greyed).</summary>
    public bool TreatsFull => !_disposed && _treatJar.IsFull(DateTimeOffset.UtcNow);

    /// <summary>While a toy is out and visible the loop runs at the moving frame rate; otherwise toys ask for nothing.</summary>
    /// A ball lying still with no fetch, drag or player needs no frames of its own: the pets' own ticks still step it (a window
    /// moving away under it makes it fly again) and check its expiry, and a press on it is an input event.
    private bool ToysNeedFrames => ToysOut && !_disposed && !ToysBlocked && ToysBusy;

    private bool ToysBusy => _laser.IsOn || _treats.Count > 0 || _ball is { State: not BallState.Resting }
        || _fetch.Stage != FetchStage.Idle || _ballDrag.IsPressed || _toyPlayers.Count > 0;

    /// <summary>Paused (user or system), hidden or concealed: toys hide and nothing plays.</summary>
    private bool ToysBlocked => Primary._paused || _pause.IsPaused || AllPetsHidden || _pets.Any(p => p._vis.IsConcealed);

    // ---------------------------------------------------------------- tray

    /// <summary>A toy item was picked in the tray menu (UI thread).</summary>
    public void OnToyCommand(TrayCommand command)
    {
        if (_disposed) return;
        try
        {
            switch (command)
            {
                case TrayCommand.ThrowBall: ThrowBallFromTray(); break;
                case TrayCommand.LaserPointer: ToggleLaser(); break;
                case TrayCommand.GiveTreat: GiveTreat(); break;
                case TrayCommand.PutToysAway: PutToysAway("tray"); break;
            }
        }
        catch (Exception ex) { ReportFailure("Toys failed", ex); }
        ScheduleAll();
    }

    /// <summary>Called whenever a toy comes out: a running prank stops (and restores), a peek or a reading nap ends.</summary>
    private void OnToyOut()
    {
        if (_prank.Active is not null || _prank.CursorGrabActive) PrankTrigger(() => _prank.OnPause());
        foreach (var p in _pets)
        {
            p.Agent.CancelVisit();
            p.Agent.EndWorkNap();
        }
        _toysHidden = false;
        _toyLastTick = null;
    }

    private void ThrowBallFromTray()
    {
        if (ToysBlocked) return;
        var now = _proc.Elapsed;
        var infos = _pets.Select(p => p.ToyInfo(false)).ToList();
        if (ToyRules.BallPet(infos) is not { } info || FindPet(info.Id) is not { } pet) return;
        var mon = MonitorOfPoint(pet._sim.Cx, pet.ToyBodyY);
        if (mon is null) return;
        var wasOut = ToysOut;
        RemoveBall(); // one ball at a time: a new throw replaces the old one
        var scale = ScaleFor(mon.Dpi);
        var (x, feet) = ToyRules.BallSpawn(info, mon.WorkArea, ToyBall.SizeFor(scale));
        _ball = new ToyBall(_world, mon.WorkArea, scale, _movement, x, feet, now);
        _ballWorld = _world;
        // A little pop into the world so it is noticed: up and away from the pet.
        _ball.Hold(now);
        _ball.Release(_world, mon.WorkArea, (x < pet._sim.Cx ? -1 : 1) * 60, _movement == MovementMode.FreeRoam ? 0 : -260, now);
        _fetch.StartRace(now); // the pets race for it, as for a ball the user throws
        _ballWin ??= CreateBallWindow();
        _ballWin.SetVisible(true);
        PresentBall();
        _ballWin.Raise();
        if (!wasOut) OnToyOut();
        LocalLog.Default.Write("INFO", "toys: ball out");
    }

    private ToyWindow CreateBallWindow()
    {
        var w = ToyWindow.Create(clickThrough: false);
        w.LeftButtonDown += c => Guarded("Ball press failed", () => BallDown(c));
        w.MouseMoved += c => Guarded("Ball drag failed", () => BallMove(c));
        w.LeftButtonUp += c => Guarded("Ball release failed", () => BallUp(c));
        return w;
    }

    private void ToggleLaser()
    {
        if (_laser.IsOn) { TurnLaserOff("tray"); return; }
        if (ToysBlocked || !ToyPointer.TryRead(out var pointer)) return;
        var wasOut = ToysOut;
        _laser.TurnOn(_proc.Elapsed, pointer.X, pointer.Y, ScaleAt(pointer.X, pointer.Y));
        _laserWin ??= ToyWindow.Create(clickThrough: true);
        _laserWin.SetVisible(true);
        PresentLaser();
        _laserWin.Raise();
        if (!wasOut) OnToyOut();
        LocalLog.Default.Write("INFO", "toys: laser on");
    }

    private void TurnLaserOff(string why)
    {
        if (!_laser.IsOn) return;
        _laser.TurnOff();
        _laserPounceAt.Clear();
        _laserWin?.SetVisible(false);
        LocalLog.Default.Write("INFO", "toys: laser off (" + why + ")");
    }

    private void GiveTreat()
    {
        if (ToysBlocked) return;
        var utc = DateTimeOffset.UtcNow;
        if (_treatJar.IsFull(utc)) return;
        var infos = _pets.Select(p => p.ToyInfo(_treats.Any(t => t.Drop.PetId == p.Id))).ToList();
        if (ToyRules.TreatPet(infos) is not { } id || FindPet(id) is not { } pet) return;
        var mon = MonitorOfPoint(pet._sim.Cx, pet.ToyBodyY);
        if (mon is null || !_treatJar.TryTake(utc)) return;
        var wasOut = ToysOut;
        var (mx, _) = pet.ToyMouth();
        var drop = new TreatDrop(id, mx, mon.WorkArea.Top, ScaleFor(mon.Dpi));
        var win = ToyWindow.Create(clickThrough: true);
        _treats.Add((drop, win));
        win.Present(ToySprites.Treat(drop.SizePx), drop.TopLeft);
        win.Raise();
        pet.ToyAwaitTreat(drop.X, _proc.Elapsed);
        if (!wasOut) OnToyOut();
        LocalLog.Default.Write("INFO", "toys: treat");
    }

    /// <summary>Puts every toy away at once (tray, panic, hide, dispose). Pets go back to their normal behaviour.</summary>
    private void PutToysAway(string why)
    {
        var had = ToysOut;
        RemoveBall();
        TurnLaserOff(why);
        foreach (var (_, win) in _treats) win.Dispose();
        _treats.Clear();
        foreach (var id in _toyPlayers) FindPet(id)?.ToyStop();
        _toyPlayers.Clear();
        _toyLastTick = null;
        if (had) LocalLog.Default.Write("INFO", "toys: put away (" + why + ")");
    }

    private void RemoveBall()
    {
        if (_ball is null) return;
        if (_fetch.CarrierId is { } c) FindPet(c)?.ToyStop();
        _fetch.Cancel();
        _ball = null;
        if (_ballDrag.IsPressed) _ballDrag.Up(default);
        _ballWin?.SetVisible(false);
    }

    // ---------------------------------------------------------------- ball drag (same feel as dragging a pet)

    private void BallDown(PxPoint cursor)
    {
        if (_disposed || _ball is null || ToysBlocked || _toysHidden) return;
        if (_fetch.CarrierId is { } c) FindPet(c)?.ToyStop(); // taken right out of the carrier's mouth
        _fetch.Cancel();
        _ball.Hold(_proc.Elapsed);
        _ballDrag.Down(cursor, _ball.TopLeft);
        _ballThrow.Clear();
        _ballThrow.Add(Stopwatch.GetTimestamp(), cursor);
        ScheduleAll();
    }

    private void BallMove(PxPoint cursor)
    {
        if (_disposed || _ball is null || !_ballDrag.IsPressed) return;
        _ballThrow.Add(Stopwatch.GetTimestamp(), cursor);
        var u = _ballDrag.Move(cursor);
        if (!u.IsDragging) return;
        _ball.MoveTo(u.TopLeft.X + _ball.SizePx / 2.0, u.TopLeft.Y + _ball.SizePx / 2.0);
        PresentBall();
    }

    private void BallUp(PxPoint cursor)
    {
        if (_disposed || _ball is null || !_ballDrag.IsPressed) return;
        var stamp = Stopwatch.GetTimestamp();
        _ballThrow.Add(stamp, cursor);
        var r = _ballDrag.Up(cursor);
        var now = _proc.Elapsed;
        if (r.WasDrag) _ball.MoveTo(r.TopLeft.X + _ball.SizePx / 2.0, r.TopLeft.Y + _ball.SizePx / 2.0);
        var est = r.WasDrag ? _ballThrow.Estimate(stamp, _ball.Scale) : default;
        // A plain click makes it hop (taskbar) or nudges it (whole desktop); a drag-and-let-go throws it like a pet.
        var (vx, vy) = est.IsThrow ? (est.VxArt, est.VyArt)
            : r.WasDrag ? (0.0, 0.0)
            : _ball.Mode == MovementMode.FreeRoam ? (0.0, -120.0) : (0.0, -320.0);
        var mon = MonitorOfPoint(_ball.Cx, _ball.CenterY);
        if (mon is not null) _ball.SetScale(ScaleFor(mon.Dpi));
        _ball.Release(_world, mon?.WorkArea ?? _ball.Area, vx, vy, now);
        _fetch.StartRace(now);
        PresentBall();
        ScheduleAll();
    }

    // ---------------------------------------------------------------- tick

    /// <summary>Once per tick, after the pets' own ticks (so the ball sits in the mouth of the frame just shown).</summary>
    private void TickToys(TimeSpan now)
    {
        if (!ToysOut) return;
        try
        {
            var dt = _toyLastTick is { } last ? Math.Clamp((now - last).TotalSeconds, 0, 0.1) : 0;
            _toyLastTick = now;
            if (!SyncToyVisibility()) return;
            if (_laser.TimedOut(now)) TurnLaserOff("timeout");

            PxPoint? cursor = ToyPointer.TryRead(out var pointer) ? pointer : null;
            _toyOrdered.Clear();
            TickTreats(now, dt);
            TickBall(now, dt, cursor);
            TickLaser(now, dt, cursor);

            // A pet mid-pounce or mid-meal takes no order (it is busy) but is still playing, whichever toy is out.
            foreach (var p in _pets)
                if (p.Agent.ToyPlay is ToyPlayStage.Pounce or ToyPlayStage.Eat) Order(p);

            // A pet that played last tick and got no order now is done: back to its normal behaviour.
            foreach (var id in _toyPlayers)
                if (!_toyOrdered.Contains(id)) FindPet(id)?.ToyStop();
            _toyPlayers.Clear();
            _toyPlayers.UnionWith(_toyOrdered);
        }
        catch (Exception ex) { ReportFailure("Toys tick failed", ex); }
    }

    /// <summary>Hides the toys while paused or concealed and shows them again after; false while they are hidden.</summary>
    private bool SyncToyVisibility()
    {
        var hide = ToysBlocked;
        if (hide == _toysHidden) return !hide;
        _toysHidden = hide;
        if (hide)
        {
            if (_ballDrag.IsPressed) _ballDrag.Up(default);
            _ballWin?.SetVisible(false);
            _laserWin?.SetVisible(false);
            foreach (var (_, w) in _treats) w.SetVisible(false);
            foreach (var id in _toyPlayers) FindPet(id)?.ToyStop();
            _toyPlayers.Clear();
            _toyLastTick = null;
            return false;
        }
        if (_ball is not null) _ballWin?.SetVisible(true);
        if (_laser.IsOn) _laserWin?.SetVisible(true);
        foreach (var (_, w) in _treats) w.SetVisible(true);
        return true;
    }

    /// <summary>Called by SetPaused: hide or show the toys at once (the paused loop does not tick at the moving rate).</summary>
    private void SyncToysOnPause()
    {
        if (!ToysOut) return;
        try { SyncToyVisibility(); }
        catch (Exception ex) { ReportFailure("Toys pause failed", ex); }
    }

    private void Order(PetInstance p) => _toyOrdered.Add(p.Id);

    private void TickTreats(TimeSpan now, double dt)
    {
        for (var i = _treats.Count - 1; i >= 0; i--)
        {
            var (drop, win) = _treats[i];
            var pet = FindPet(drop.PetId);
            if (pet is null || !(pet.ToyFree || pet.Agent.ToyPlay == ToyPlayStage.Watch))
            {
                // The pet cannot catch it any more: another pet without a treat coming may; otherwise it is gone.
                var infos = _pets.Select(q => q.ToyInfo(_treats.Any(t => t.Drop.PetId == q.Id))).ToList();
                if (ToyRules.TreatPet(infos) is { } other && FindPet(other) is { } next) { drop.Retarget(other); pet = next; }
                else pet = null;
            }
            if (pet is null || drop.TimedOut)
            {
                win.Dispose();
                _treats.RemoveAt(i);
                continue;
            }
            var (mx, my) = pet.ToyMouth();
            if (drop.Step(dt, mx, my))
            {
                win.Dispose();
                _treats.RemoveAt(i);
                pet.ToyEatTreat(now);
                Order(pet);
                PlayToyTone(ToneKind.TreatCrunch);
                continue;
            }
            pet.ToyAwaitTreat(drop.X, now);
            Order(pet);
            if (MonitorOfPoint(drop.X, drop.Y) is { } m && _fsMonitors.Contains(m.Index)) win.SetVisible(false);
            else
            {
                win.SetVisible(true);
                win.Present(ToySprites.Treat(drop.SizePx), drop.TopLeft);
            }
        }
    }

    private void TickBall(TimeSpan now, double dt, PxPoint? cursor)
    {
        if (_ball is not { } ball) return;
        if (ball.IsExpired(now))
        {
            RemoveBall();
            LocalLog.Default.Write("INFO", "toys: ball expired");
            return;
        }
        if (ball.Mode != _movement) ball.SetMode(_movement);
        if (ball.State == BallState.Held && !_ballDrag.IsPressed)
        {
            // The drag ended without a BallUp (the toys were hidden mid-drag): let it drop, so it never hangs in the air.
            var area = MonitorOfPoint(ball.Cx, ball.CenterY)?.WorkArea ?? ball.Area;
            ball.Release(_world, area, 0, 0, now);
            _ballWorld = _world;
        }
        if (ball.State is BallState.Resting or BallState.Flying)
        {
            if (!ReferenceEquals(_ballWorld, _world))
            {
                _ballWorld = _world;
                var mon = MonitorOfPoint(ball.Cx, ball.CenterY);
                ball.SetWorld(_world, mon?.WorkArea ?? ball.Area);
            }
            if (ball.Step(dt).Squeak) PlayToyTone(ToneKind.BallSqueak);
        }

        // The fetch game (not while the user holds the ball).
        if (!_ballDrag.IsPressed && _fetch.Stage != FetchStage.Idle)
        {
            var free = ball.Mode == MovementMode.FreeRoam;
            _fetchPets.Clear();
            foreach (var p in _pets)
            {
                var (mx, my) = p.ToyMouth();
                var usable = !_toyOrdered.Contains(p.Id) && (p.ToyFree || _fetch.CarrierId == p.Id && p.Agent.ToyPlay == ToyPlayStage.Move);
                _fetchPets.Add(new FetchPet(p.Id, p._sim.Cx, p._sim.FeetY, mx, my, usable,
                    usable && p.Agent.CanWalkToToy(ball.Cx, ball.FeetY), p.Agent.ToyArrived));
            }
            _fetchOrders.Clear();
            var fb = new FetchBall(ball.Cx, ball.CenterY, ball.Radius, ball.Grounded, _ballDrag.IsPressed, ball.Area);
            var ev = _fetch.Update(now, fb, _fetchPets, cursor is { } c ? (c.X, c.Y) : null, free, _fetchOrders);
            foreach (var o in _fetchOrders)
            {
                if (FindPet(o.PetId) is not { } p) continue;
                switch (o.Kind)
                {
                    case FetchOrderKind.RunTo: p.ToyGo(o.X, o.Y, mouthAt: true, run: true); Order(p); break;
                    case FetchOrderKind.CarryTo: p.ToyGo(o.X, o.Y, mouthAt: true, run: true); Order(p); break;
                    case FetchOrderKind.Chase: p.ToyGo(o.X, o.Y, mouthAt: false, run: true); Order(p); break;
                    case FetchOrderKind.Stop: break; // no order: the end-of-tick pass lets it go
                }
            }
            switch (ev.Kind)
            {
                case FetchEventKind.PickedUp when FindPet(ev.PetId) is { } winner:
                    ball.Carry(now);
                    winner.ToyGotBall(now);
                    Order(winner); // it keeps playing: the carry order comes next tick
                    PlayToyTone(ToneKind.BallSqueak);
                    _ballWin?.Raise();
                    break;
                case FetchEventKind.Dropped:
                    if (ball.State == BallState.Carried)
                    {
                        var dir = FindPet(ev.PetId) is { } q && q.Agent.View.FacingLeft ? -1 : 1;
                        var mon = MonitorOfPoint(ball.Cx, ball.CenterY);
                        ball.Release(_world, mon?.WorkArea ?? ball.Area, dir * 40, free ? 0 : -60, now);
                        _ballWorld = _world;
                    }
                    if (ev.Arrived && FindPet(ev.PetId) is { } giver) giver.ToyBroughtBall(now); // a heart only for a ball brought all the way
                    break;
            }
        }

        // In a mouth: just in front of the mouth of the frame on screen.
        if (ball.State == BallState.Carried && _fetch.CarrierId is { } cid && FindPet(cid) is { } carrier)
        {
            var (mx, my) = carrier.ToyMouth();
            var face = carrier.Agent.View.FacingLeft ? -1 : 1;
            ball.MoveTo(mx + face * ball.Radius * 0.6, my + ball.Radius * 0.35);
        }
        else if (ball.State == BallState.Carried && !_ballDrag.IsPressed)
        {
            var mon = MonitorOfPoint(ball.Cx, ball.CenterY);
            ball.Release(_world, mon?.WorkArea ?? ball.Area, 0, 0, now); // the carrier vanished: the ball falls
        }

        var hidden = PropFullscreen.ShouldHide(_fsMonitors, _monitors, ball.Cx, ball.FeetY, ball.SizePx);
        _ballWin?.SetVisible(!hidden);
        if (!hidden) PresentBall();
    }

    private WorldGeometry? _ballWorld;

    private void PresentBall()
    {
        if (_ball is not { } b || _ballWin is null) return;
        _ballWin.Present(ToySprites.Ball(b.SizePx, b.Angle), b.TopLeft);
    }

    private void TickLaser(TimeSpan now, double dt, PxPoint? cursor)
    {
        if (!_laser.IsOn) return;
        if (cursor is { } c) _laser.Follow(c.X, c.Y, ScaleAt(c.X, c.Y), dt);
        var dotMon = MonitorOfPoint(_laser.X, _laser.Y);
        if (dotMon is not null && _fsMonitors.Contains(dotMon.Index))
        {
            _laserWin?.SetVisible(false);
            return;
        }
        _laserWin?.SetVisible(true);
        PresentLaser();

        foreach (var p in _pets)
        {
            if (_toyOrdered.Contains(p.Id) || !p.ToyFree) continue;
            var free = p.Agent.FreeRoaming;
            var petMon = MonitorOfPoint(p._sim.Cx, p.ToyBodyY);
            var same = free
                ? FreeRoam.SameArea(p._sim.World, p._sim.Cx, p._sim.FeetY, _laser.X, _laser.Y + p._size / 2.0, p._size)
                : petMon is not null && dotMon is not null && petMon.Index == dotMon.Index;
            var ready = !_laserPounceAt.TryGetValue(p.Id, out var at) || (now - at).TotalSeconds >= LaserChase.PounceCooldownSeconds;
            var (mx, my) = p.ToyMouth();
            var move = LaserChase.Plan(new LaserPet(p._sim.Cx, p._sim.FeetY, mx, my, p._bodyWidthPx,
                free ? 0 : p._sim.JumpHeightPx, p.Agent.View.FacingLeft, same, ready), _laser.X, _laser.Y, free);
            switch (move.Kind)
            {
                case LaserMoveKind.Run:
                    p.ToyGo(move.X, move.Y, mouthAt: true, run: true);
                    break;
                case LaserMoveKind.Pounce:
                    if (p.ToyPounceAt(move.Dir, now))
                    {
                        _laserPounceAt[p.Id] = now;
                        PlayToyTone(ToneKind.LaserChirp);
                    }
                    break;
                default:
                    p.ToyLook(move.Dir);
                    break;
            }
            Order(p);
        }
    }

    private void PresentLaser()
    {
        if (_laserWin is null || !_laser.IsOn) return;
        var dot = (int)Math.Round(LaserPointer.DotArt * ScaleAt(_laser.X, _laser.Y));
        var frame = ToySprites.Laser(dot);
        var tl = new PxPoint((int)Math.Round(_laser.X - frame.Width / 2.0), (int)Math.Round(_laser.Y - frame.Height / 2.0));
        _laserWin.Present(frame, tl);
    }

    // ---------------------------------------------------------------- helpers

    private MonitorInfo? MonitorOfPoint(double x, double y) =>
        double.IsFinite(x) && double.IsFinite(y)
            ? MonitorLayoutMath.FindMonitorForAnchor(_monitors, new PxPoint((int)Math.Round(x), (int)Math.Round(y)))
              ?? (_monitors.Count > 0 ? _monitors[0] : null)
            : null;

    private double ScaleAt(double x, double y) => MonitorOfPoint(x, y) is { } m ? ScaleFor(m.Dpi) : ScaleFor(96);

    /// <summary>A toy sound (ball squeak, treat crunch, laser chirp): only when "Play sounds" is on, through the shared gates and gap.</summary>
    private void PlayToyTone(ToneKind kind)
    {
        if (!SoundsOn) return;
        if (!_soundSched.TryEvent(_proc.Elapsed)) { _skipped.Note(SoundSilence.MinGap); return; }
        PlayTone(kind);
    }

    /// <summary>Releases the toy windows (controller Dispose).</summary>
    private void DisposeToys()
    {
        try
        {
            _ball = null;
            _laser.TurnOff();
            foreach (var (_, w) in _treats) w.Dispose();
            _treats.Clear();
            _ballWin?.Dispose();
            _ballWin = null;
            _laserWin?.Dispose();
            _laserWin = null;
        }
        catch { }
    }
}

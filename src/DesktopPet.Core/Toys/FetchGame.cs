namespace DesktopPet.Core.Toys;

/// <summary>Where the fetch game is: nothing going on, pets racing to the ball, or one pet carrying it back.</summary>
public enum FetchStage { Idle, Race, Carry }

/// <summary>
/// What a pet is told to do this tick. RunTo and CarryTo name the point its MOUTH should reach (the ball, the drop spot);
/// Chase names the carrier's feet point; Stop ends the pet's part (it goes back to its normal behaviour).
/// </summary>
public enum FetchOrderKind { RunTo, CarryTo, Chase, Stop }

public readonly record struct FetchOrder(int PetId, FetchOrderKind Kind, double X, double Y);

public enum FetchEventKind { None, PickedUp, Dropped, GaveUp }

/// <summary>What the fetch game did this tick. <see cref="Arrived"/>: a Dropped ball was brought all the way (not dropped because the carrier
/// was picked up, fell, hid or ran out of time).</summary>
public readonly record struct FetchEvent(FetchEventKind Kind, int PetId, bool Arrived = false);

/// <summary>
/// One pet as the fetch game sees it (physical px). <see cref="Usable"/>: shown, awake, free and not handled by the user.
/// <see cref="CanReachBall"/>: on the taskbar and windows, the ball lies on the pet's own floor or window top; on the whole
/// desktop, in the pet's work area. <see cref="CarryArrived"/>: the pet's move ended (arrived or blocked by an edge).
/// </summary>
public readonly record struct FetchPet(int Id, double Cx, double FeetY, double MouthX, double MouthY, bool Usable,
    bool CanReachBall, bool CarryArrived = false);

/// <summary>The ball as the fetch game sees it: centre, radius, whether it lies on the floor, whether the user holds it, its area.</summary>
public readonly record struct FetchBall(double Cx, double CenterY, double Radius, bool Grounded, bool HeldByUser, PxRect Area);

/// <summary>
/// Toys (0.3.0): the fetch race. After the user lets go of the ball, every usable pet on the ball's monitor races to it; the first
/// whose mouth reaches the lying ball picks it up and carries it back to the cursor (on the taskbar and windows: along its own
/// floor to the spot below the cursor), where it drops it. The others chase the carrier for a few seconds, then give up. Pure:
/// no clock (times are passed in), no Win32. The controller turns the orders into pet moves and keeps the ball in the carrier's
/// mouth.
/// </summary>
public sealed class FetchGame
{
    /// <summary>The race ends without a winner after this long.</summary>
    public const double RaceMaxSeconds = 15;

    /// <summary>A carry that has not arrived by then drops the ball where it is.</summary>
    public const double CarryMaxSeconds = 12;

    /// <summary>The losers chase the carrier this long, then give up.</summary>
    public const double ChaseSeconds = 3.5;

    /// <summary>The mouth picks the ball up within this many ball radii of its centre (plus 4 px).</summary>
    public const double PickupRadii = 1.6;

    /// <summary>The carrier drops the ball once its mouth is this many ball radii (plus 6 px) from the drop spot.</summary>
    public const double DropRadii = 3;

    private readonly HashSet<int> _gaveUp = new();
    private TimeSpan _stageStart;

    public FetchStage Stage { get; private set; }

    /// <summary>The pet carrying the ball (Carry stage only).</summary>
    public int? CarrierId { get; private set; }

    /// <summary>The user let go of the ball: the race starts (a race or carry already running starts over).</summary>
    public void StartRace(TimeSpan now)
    {
        Stage = FetchStage.Race;
        CarrierId = null;
        _gaveUp.Clear();
        _stageStart = now;
    }

    /// <summary>Ends the game at once (ball picked up by the user, put away, expired). No orders are produced.</summary>
    public void Cancel()
    {
        Stage = FetchStage.Idle;
        CarrierId = null;
        _gaveUp.Clear();
    }

    /// <summary>
    /// Advances the game and appends this tick's orders. <paramref name="cursor"/> is the drop target (null: drop where the carrier
    /// is). Every pet that took part and is told to stop gets exactly one Stop order.
    /// </summary>
    public FetchEvent Update(TimeSpan now, FetchBall ball, IReadOnlyList<FetchPet> pets, (double X, double Y)? cursor, bool freeRoam,
        List<FetchOrder> orders)
    {
        switch (Stage)
        {
            case FetchStage.Race: return UpdateRace(now, ball, pets, freeRoam, orders);
            case FetchStage.Carry: return UpdateCarry(now, ball, pets, cursor, freeRoam, orders);
            default: return default;
        }
    }

    /// <summary>Pets that race: usable and inside the ball's work area.</summary>
    public static bool Races(FetchPet p, PxRect area) =>
        p.Usable && double.IsFinite(p.Cx) && double.IsFinite(p.FeetY)
        && area.Contains(new PxPoint((int)Math.Floor(p.Cx), (int)Math.Floor(p.FeetY - 1)));

    /// <summary>
    /// The mouth is on the ball. On the taskbar and windows only the horizontal distance counts (the pet bends down to a ball on
    /// its own floor); on the whole desktop the 2D distance.
    /// </summary>
    public static bool CanPickUp(FetchPet p, FetchBall b, bool freeRoam) =>
        p.Usable && p.CanReachBall && b.Grounded && !b.HeldByUser && MouthDistance(p, b, freeRoam) <= PickupRadii * b.Radius + 4;

    private static double MouthDistance(FetchPet p, FetchBall b, bool freeRoam)
    {
        var dx = p.MouthX - b.Cx;
        if (!freeRoam) return Math.Abs(dx);
        var dy = p.MouthY - b.CenterY;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private FetchEvent UpdateRace(TimeSpan now, FetchBall ball, IReadOnlyList<FetchPet> pets, bool freeRoam, List<FetchOrder> orders)
    {
        if (ball.HeldByUser || (now - _stageStart).TotalSeconds >= RaceMaxSeconds)
        {
            foreach (var p in pets)
                if (Races(p, ball.Area)) orders.Add(new FetchOrder(p.Id, FetchOrderKind.Stop, 0, 0));
            Cancel();
            return new FetchEvent(ball.HeldByUser ? FetchEventKind.None : FetchEventKind.GaveUp, -1);
        }

        FetchPet? winner = null;
        var best = double.MaxValue;
        foreach (var p in pets)
        {
            if (!Races(p, ball.Area) || !CanPickUp(p, ball, freeRoam)) continue;
            var d = MouthDistance(p, ball, freeRoam);
            if (d < best || (d == best && winner is { } w && p.Id < w.Id)) { best = d; winner = p; }
        }
        if (winner is { } win)
        {
            Stage = FetchStage.Carry;
            CarrierId = win.Id;
            _stageStart = now;
            foreach (var p in pets)
                if (p.Id != win.Id && Races(p, ball.Area)) orders.Add(new FetchOrder(p.Id, FetchOrderKind.Chase, win.Cx, win.FeetY));
            return new FetchEvent(FetchEventKind.PickedUp, win.Id);
        }

        foreach (var p in pets)
            if (Races(p, ball.Area)) orders.Add(new FetchOrder(p.Id, FetchOrderKind.RunTo, ball.Cx, ball.CenterY));
        return default;
    }

    private FetchEvent UpdateCarry(TimeSpan now, FetchBall ball, IReadOnlyList<FetchPet> pets, (double X, double Y)? cursor,
        bool freeRoam, List<FetchOrder> orders)
    {
        FetchPet? carrier = null;
        foreach (var p in pets)
            if (p.Id == CarrierId) carrier = p;
        var elapsed = (now - _stageStart).TotalSeconds;

        var forced = carrier is not { Usable: true } || ball.HeldByUser || elapsed >= CarryMaxSeconds;
        var drop = forced;
        var goal = (0.0, 0.0);
        if (!drop)
        {
            var c = carrier!.Value;
            goal = CarryGoal(cursor, ball.Area, ball.Radius, freeRoam, c);
            var dx = c.MouthX - goal.Item1;
            var dy = freeRoam ? c.MouthY - goal.Item2 : 0;
            drop = c.CarryArrived || Math.Sqrt(dx * dx + dy * dy) <= DropRadii * ball.Radius + 6;
        }

        if (drop)
        {
            var id = CarrierId ?? -1;
            foreach (var p in pets)
                if ((Races(p, ball.Area) && !_gaveUp.Contains(p.Id)) || p.Id == id) orders.Add(new FetchOrder(p.Id, FetchOrderKind.Stop, 0, 0));
            Cancel();
            return new FetchEvent(FetchEventKind.Dropped, id, Arrived: !forced);
        }

        var cr = carrier!.Value;
        orders.Add(new FetchOrder(cr.Id, FetchOrderKind.CarryTo, goal.Item1, goal.Item2));
        foreach (var p in pets)
        {
            if (p.Id == cr.Id || !Races(p, ball.Area) || _gaveUp.Contains(p.Id)) continue;
            if (elapsed >= ChaseSeconds)
            {
                _gaveUp.Add(p.Id);
                orders.Add(new FetchOrder(p.Id, FetchOrderKind.Stop, 0, 0));
            }
            else orders.Add(new FetchOrder(p.Id, FetchOrderKind.Chase, cr.Cx, cr.FeetY));
        }
        return default;
    }

    /// <summary>
    /// Where the carrier brings the ball (its mouth target). Whole desktop: a little below the cursor, inside the ball's work area.
    /// Taskbar and windows: the spot on the carrier's own floor below the cursor (x only; the walk stops at an edge). No cursor:
    /// right where the carrier is (it drops the ball at once).
    /// </summary>
    public static (double X, double Y) CarryGoal((double X, double Y)? cursor, PxRect area, double ballRadius, bool freeRoam, FetchPet carrier)
    {
        if (cursor is not { } c || !double.IsFinite(c.X) || !double.IsFinite(c.Y)) return (carrier.MouthX, carrier.MouthY);
        var margin = Math.Max(2, ballRadius * 2);
        var x = Math.Clamp(c.X, area.Left + margin, Math.Max(area.Left + margin, area.Right - margin));
        if (!freeRoam) return (x, carrier.MouthY);
        var y = Math.Clamp(c.Y + ballRadius * 3, area.Top + margin, Math.Max(area.Top + margin, area.Bottom - margin));
        return (x, y);
    }
}

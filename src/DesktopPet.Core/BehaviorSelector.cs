namespace DesktopPet.Core;

public enum Behavior { Idle, Walk, Run, Sit, Sleep, Jump, Climb, Reach, Chase, Eat, GoHome, Look, IconPlay }

/// <summary>ClimbWallDirection: -1 left, +1 right, 0 none. ReachDirection (D-15): -1/+1 when a window top can be
/// hopped onto, 0 none. All distances in art px.</summary>
public readonly record struct SelectionContext(
    double RoomLeftArt, double RoomRightArt, int ClimbWallDirection, double ClimbWallDistanceArt,
    bool SleepAllowed, Behavior? Previous, int ReachDirection = 0, double ReachApproachArt = 0,
    NeedsBias? Bias = null, ApproachHint Food = default, ApproachHint Home = default, ApproachHint Chase = default,
    int LookDirection = 0, double DurationScale = 1.0,
    ApproachHint Play = default);

public readonly record struct BehaviorPlan(Behavior Kind, int Direction, double DistanceArt, TimeSpan Duration, bool ViaReach = false, bool ViaWall = false);

/// <summary>Pure weighted behaviour picker (D-01..D-05). Numbers are art px; the agent applies scale.</summary>
public sealed class BehaviorSelector
{
    public const double WalkSpeedArt = 45, RunSpeedArt = 130;

    public const double WeightIdle = 30, WeightWalk = 30, WeightRun = 10, WeightSit = 12,
        WeightSleep = 8, WeightJump = 10, WeightClimb = 6, WeightReach = 8,
        WeightChase = 6, WeightLook = 8, WeightIconPlay = 200;
    public static readonly int CandidateCapacity = Enum.GetValues<Behavior>().Length;
    public const double ClimbReachArt = 400;
    public const double MinRoomArt = 40;
    public const double WalkMinArt = 40, WalkMaxArt = 400, RunMinArt = 100, RunMaxArt = 600;
    public const double EdgeBiasBase = 0.25;

    private readonly Random _rng;

    public BehaviorSelector(Random rng) => _rng = rng;

    /// <summary>The pet's species habits; set by the host when the pet or its skin changes.</summary>
    public SpeciesTraits Traits { get; set; } = SpeciesTraits.Neutral;

    public BehaviorPlan Next(SelectionContext ctx)
    {
        var cands = new (Behavior Kind, double Weight)[CandidateCapacity];
        var bias = ctx.Bias ?? NeedsBias.Neutral;
        var n = 0;
        void Add(Behavior b, double w)
        {
            if (!(w > 0)) return;
            if (ctx.Previous == b && b != Behavior.Walk) return;
            cands[n++] = (b, w);
        }
        Add(Behavior.Idle, WeightIdle);
        Add(Behavior.Walk, WeightWalk * bias.WalkMultiplier);
        Add(Behavior.Run, WeightRun * bias.RunMultiplier * Traits.Run);
        Add(Behavior.Sit, WeightSit * bias.SitMultiplier * Traits.Sit);
        if (ctx.SleepAllowed) Add(Behavior.Sleep, WeightSleep * bias.SleepMultiplier * Traits.Sleep);
        Add(Behavior.Jump, WeightJump * bias.JumpMultiplier * Traits.Jump);
        if (ctx.ClimbWallDirection != 0 && ctx.ClimbWallDistanceArt <= ClimbReachArt) Add(Behavior.Climb, WeightClimb * Traits.Climb);
        if (ctx.ReachDirection != 0) Add(Behavior.Reach, WeightReach);
        if (ctx.Food.Available) Add(Behavior.Eat, bias.EatWeight);
        if (ctx.Home.Available) Add(Behavior.GoHome, bias.GoHomeWeight);
        if (ctx.Chase.Available) Add(Behavior.Chase, WeightChase * bias.ChaseMultiplier);
        if (ctx.LookDirection != 0) Add(Behavior.Look, WeightLook * bias.LookMultiplier);
        if (ctx.Play.Available) Add(Behavior.IconPlay, WeightIconPlay);
        if (n == 0) return IdlePlan(ctx.DurationScale);

        double total = 0;
        for (var i = 0; i < n; i++) total += cands[i].Weight;
        var roll = _rng.NextDouble() * total;
        var kind = cands[n - 1].Kind;
        for (var i = 0; i < n; i++)
        {
            roll -= cands[i].Weight;
            if (roll < 0) { kind = cands[i].Kind; break; }
        }

        switch (kind)
        {
            case Behavior.Idle: return IdlePlan(ctx.DurationScale);
            case Behavior.Sit: return new(kind, 0, 0, Secs(4, 10) * ctx.DurationScale);
            case Behavior.Sleep: return new(kind, 0, 0, Secs(15, 40));
            case Behavior.Climb: return new(kind, ctx.ClimbWallDirection, 0, Secs(2, 6));
            case Behavior.Jump: return new(kind, PickDirection(ctx), 0, TimeSpan.Zero);
            case Behavior.Eat: return new(kind, ctx.Food.Direction, ctx.Food.DistanceArt, Secs(5.5, 6.5), ctx.Food.ViaReach);
            case Behavior.GoHome: return new(kind, ctx.Home.Direction, ctx.Home.DistanceArt, TimeSpan.Zero, ctx.Home.ViaReach);
            case Behavior.Chase: return new(kind, ctx.Chase.Direction, ctx.Chase.DistanceArt, TimeSpan.FromSeconds(CursorFollow.ChaseMaxSeconds), ctx.Chase.ViaReach, ctx.Chase.ViaWall);
            case Behavior.IconPlay: return new BehaviorPlan(kind, ctx.Play.Direction, ctx.Play.DistanceArt, TimeSpan.Zero, ctx.Play.ViaReach);
            case Behavior.Look: return new(kind, ctx.LookDirection, 0, Secs(1.5, 3));
            case Behavior.Reach: return new(kind, ctx.ReachDirection, ctx.ReachApproachArt, TimeSpan.Zero);
            default:
            {
                var dir = PickDirection(ctx);
                var room = dir < 0 ? ctx.RoomLeftArt : ctx.RoomRightArt;
                if (room < MinRoomArt)
                {
                    dir = -dir;
                    room = dir < 0 ? ctx.RoomLeftArt : ctx.RoomRightArt;
                    if (room < MinRoomArt) return IdlePlan(ctx.DurationScale);
                }
                var run = kind == Behavior.Run;
                var lo = run ? RunMinArt : WalkMinArt;
                var hi = run ? RunMaxArt : WalkMaxArt;
                var dist = Math.Min(lo + _rng.NextDouble() * (hi - lo), room);
                var speed = run ? RunSpeedArt : WalkSpeedArt;
                return new(kind, dir, dist, TimeSpan.FromSeconds(dist / speed));
            }
        }
    }

    private BehaviorPlan IdlePlan(double durationScale) => new(Behavior.Idle, 0, 0, Secs(2, 6) * durationScale);

    private TimeSpan Secs(double lo, double hi) => TimeSpan.FromSeconds(lo + _rng.NextDouble() * (hi - lo));

    private int PickDirection(SelectionContext ctx)
    {
        var sum = ctx.RoomLeftArt + ctx.RoomRightArt;
        var fL = sum <= 0 ? 0.5 : ctx.RoomLeftArt / sum;
        var wl = EdgeBiasBase + fL;
        var wr = EdgeBiasBase + (1 - fL);
        return _rng.NextDouble() < wl / (wl + wr) ? -1 : 1;
    }
}

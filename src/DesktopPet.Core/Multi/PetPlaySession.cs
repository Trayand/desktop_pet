namespace DesktopPet.Core.Multi;

public enum PlayOrderKind { Keep, MoveTo, Pose, Nap }

/// <summary>A small extra the caller shows with an order: an emote, a mood, a sound. Never changes behaviour.</summary>
public enum PlayCue { None, Excited, Exclaim, Catch, Heart, Zz }

/// <summary>
/// What one pet should do now. Keep: carry on. MoveTo: walk (or run) to X, FeetY. Pose: hold the logical action
/// <see cref="Anim"/> for <see cref="Seconds"/>, facing <see cref="Face"/> (-1 left, +1 right, 0 keep). Nap: sleep where it
/// stands (or keep sleeping) for <see cref="Seconds"/>.
/// </summary>
public readonly record struct PlayOrder(
    PlayOrderKind Kind, double X = 0, double FeetY = 0, bool Run = false, string Anim = "idle", double Seconds = 0, int Face = 0,
    PlayCue Cue = PlayCue.None)
{
    public static PlayOrder Keep => default;
    public static PlayOrder MoveTo(double x, double feetY, bool run, PlayCue cue = PlayCue.None) => new(PlayOrderKind.MoveTo, x, feetY, run, Cue: cue);
    public static PlayOrder Pose(string anim, double seconds, int face, PlayCue cue = PlayCue.None) => new(PlayOrderKind.Pose, Anim: anim, Seconds: seconds, Face: face, Cue: cue);
    public static PlayOrder Nap(double seconds, int face, PlayCue cue = PlayCue.None) => new(PlayOrderKind.Nap, Anim: "sleep", Seconds: seconds, Face: face, Cue: cue);
}

/// <summary>
/// One pet as the session sees it each tick. Ready: not walking to a play spot and not holding a play pose. Usable: still free
/// to play (false when held, hidden, paused, in the house, eating, chasing the cursor, mid-prank). Asleep: sleeping where it
/// stands (the cuddle nap partner must stay asleep).
/// </summary>
public readonly record struct PlayActor(int Id, double X, double FeetY, double Scale, bool Ready, bool Usable = true, bool Asleep = false);

/// <summary>Orders for the session's A and B this tick. Done: the session is over (the last orders, if any, still apply).</summary>
public readonly record struct PlayStep(PlayOrder ForA, PlayOrder ForB, bool Done)
{
    public static PlayStep End => new(PlayOrder.Keep, PlayOrder.Keep, true);
}

/// <summary>
/// The state machine of one running interaction between two pets (pure; time and randomness are supplied). Each kind is a
/// short script of moves and poses built from the pets' existing walk, run, rest and pose machinery, with a deadline on every
/// stage so nothing waits forever:
/// <list type="bullet">
/// <item>Tag: A chases B, B runs off; a touch swaps the roles (the tagged pet bounces, then gives chase) until
/// <see cref="TagChases"/> chases are done, then both sit and rest facing each other.</item>
/// <item>Play-fight: they meet in the middle, wiggle and bounce facing each other, then run apart. A goose wins against any
/// other species: it stays and looks pleased while the other runs.</item>
/// <item>Grooming: A walks up and licks B (the eat pose, facing it) twice while B sits, then looks happy.</item>
/// <item>Cuddle nap: sleepy A walks to sleeping B and lies down beside it; both nap facing each other.</item>
/// </list>
/// Any pet that stops being usable ends the session at once.
/// </summary>
public sealed class PetPlaySession
{
    public const int TagChases = 3; // two role swaps
    public const double TagRoundSeconds = 7, TagTouchArt = 34, TagStopArt = 20, TagFleeArt = 150, TagBounceSeconds = 0.7, TagTurnSeconds = 2.0, TagRestSeconds = 5;
    public const double MeetGapArt = 22, ApproachSeconds = 9, FightRunArt = 160, WinnerPoseSeconds = 1.8;
    public const double GroomGapArt = 30, GroomFirstSeconds = 2.6, GroomSecondSeconds = 2.0;
    public const double CuddleGapArt = 30, CuddleApproachSeconds = 12, CuddleNapMinSeconds = 45, CuddleNapMaxSeconds = 75;

    /// <summary>A stage that waits for poses gives up this long after their planned end.</summary>
    public const double PoseSlackSeconds = 1.5;

    /// <summary>The play-fight wiggle: (logical action, seconds) per beat.</summary>
    public static readonly IReadOnlyList<(string Anim, double Seconds)> FightBeats = new[]
    {
        ("struggle", 1.4), ("jump", 0.7), ("struggle", 1.2),
    };

    private enum Stage { Start, Chase, Turn, Meet, Fight, Approach, Groom1, Groom2, Done }

    private readonly Random _rng;
    private readonly HouseGuest _speciesA, _speciesB;
    private Stage _stage = Stage.Start;
    private TimeSpan _stageEnds;
    private bool _chaserIsA = true;
    private int _beat;

    public PlayKind Kind { get; }
    public int A { get; }
    public int B { get; }
    public MovementMode Mode { get; }

    /// <summary>Tag: chases finished so far (each touch ends one).</summary>
    public int Chases { get; private set; }

    /// <summary>Tag: the current chaser.</summary>
    public int Chaser => _chaserIsA ? A : B;

    public bool IsDone => _stage == Stage.Done;

    public PetPlaySession(PlayPick pick, MovementMode mode, Random rng, HouseGuest speciesA = HouseGuest.Other, HouseGuest speciesB = HouseGuest.Other)
    {
        Kind = pick.Kind;
        A = pick.A;
        B = pick.B;
        Mode = mode;
        _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        _speciesA = speciesA;
        _speciesB = speciesB;
    }

    /// <summary>The play-fight winner: the goose when exactly one of the two is a goose; otherwise nobody (both run apart).</summary>
    public static int? FightWinner(int a, HouseGuest sa, int b, HouseGuest sb) =>
        (sa == HouseGuest.Goose) == (sb == HouseGuest.Goose) ? null : sa == HouseGuest.Goose ? a : b;

    /// <summary>One tick. <paramref name="a"/> and <paramref name="b"/> must be this session's A and B.</summary>
    public PlayStep Update(PlayActor a, PlayActor b, TimeSpan now)
    {
        if (_stage == Stage.Done) return PlayStep.End;
        if (!a.Usable || !b.Usable || a.Id != A || b.Id != B || !Finite(a) || !Finite(b)) return Finish();
        return Kind switch
        {
            PlayKind.Tag => Tag(a, b, now),
            PlayKind.PlayFight => Fight(a, b, now),
            PlayKind.Groom => Groom(a, b, now),
            PlayKind.CuddleNap => Cuddle(a, b, now),
            _ => Finish(),
        };
    }

    // ---------------------------------------------------------------- tag

    private PlayStep Tag(PlayActor a, PlayActor b, TimeSpan now)
    {
        var chaser = _chaserIsA ? a : b;
        var runner = _chaserIsA ? b : a;
        switch (_stage)
        {
            case Stage.Start:
            {
                _stage = Stage.Chase;
                _stageEnds = now + TimeSpan.FromSeconds(TagRoundSeconds);
                var c = ChaseOrder(chaser, runner, PlayCue.Excited);
                var r = FleeOrder(runner, chaser, TagFleeArt, PlayCue.Excited);
                return Orders(c, r, false);
            }
            case Stage.Chase:
            {
                if (Distance(chaser, runner) <= TagTouchArt * chaser.Scale)
                {
                    Chases++;
                    if (Chases >= TagChases) return RestTogether(a, b);
                    // Tagged: the runner bounces ("you're it"), the old chaser runs off; the roles swap.
                    _chaserIsA = !_chaserIsA;
                    _stage = Stage.Turn;
                    _stageEnds = now + TimeSpan.FromSeconds(TagTurnSeconds);
                    var bounce = PlayOrder.Pose("jump", TagBounceSeconds, Face(runner, chaser), PlayCue.Catch);
                    var flee = FleeOrder(chaser, runner, TagFleeArt);
                    return Orders(flee, bounce, false); // (old chaser, new chaser)
                }
                if (now >= _stageEnds) return RestTogether(a, b);
                return Orders(ChaseOrder(chaser, runner), PlayOrder.Keep, false);
            }
            case Stage.Turn:
            {
                if (!chaser.Ready && now < _stageEnds) return Wait();
                _stage = Stage.Chase;
                _stageEnds = now + TimeSpan.FromSeconds(TagRoundSeconds);
                return Orders(ChaseOrder(chaser, runner), PlayOrder.Keep, false);
            }
            default:
                return Finish();
        }

        // Orders are built as (chaser, runner) or (old chaser, new chaser); map them back to (A, B).
        PlayStep Orders(PlayOrder first, PlayOrder second, bool done)
        {
            var firstIsA = _stage == Stage.Turn ? !_chaserIsA : _chaserIsA;
            return firstIsA ? new PlayStep(first, second, done) : new PlayStep(second, first, done);
        }
    }

    private PlayOrder ChaseOrder(PlayActor chaser, PlayActor runner, PlayCue cue = PlayCue.None)
    {
        var (x, y) = Beside(runner, chaser, TagStopArt);
        return PlayOrder.MoveTo(x, y, true, cue);
    }

    private PlayOrder FleeOrder(PlayActor mover, PlayActor from, double distanceArt, PlayCue cue = PlayCue.None)
    {
        var dir = mover.X >= from.X ? 1 : -1;
        if (mover.X == from.X) dir = _rng.Next(2) == 0 ? -1 : 1;
        var y = mover.FeetY;
        if (Mode == MovementMode.FreeRoam)
        {
            // Away in 2D: along the line between them, mostly sideways.
            var dx = mover.X - from.X;
            var dy = mover.FeetY - from.FeetY;
            var len = Math.Sqrt(dx * dx + dy * dy);
            if (len > 1) y = mover.FeetY + dy / len * distanceArt * mover.Scale * 0.5;
        }
        return PlayOrder.MoveTo(mover.X + dir * distanceArt * mover.Scale, y, true, cue);
    }

    private PlayStep RestTogether(PlayActor a, PlayActor b)
    {
        _stage = Stage.Done;
        return new PlayStep(PlayOrder.Pose("sit", TagRestSeconds, Face(a, b)), PlayOrder.Pose("sit", TagRestSeconds, Face(b, a)), true);
    }

    // ---------------------------------------------------------------- play-fight

    private PlayStep Fight(PlayActor a, PlayActor b, TimeSpan now)
    {
        switch (_stage)
        {
            case Stage.Start:
            {
                _stage = Stage.Meet;
                _stageEnds = now + TimeSpan.FromSeconds(ApproachSeconds);
                var side = b.X >= a.X ? 1 : -1;
                var mid = (a.X + b.X) / 2;
                var midY = (a.FeetY + b.FeetY) / 2;
                var ay = Mode == MovementMode.FreeRoam ? midY : a.FeetY;
                var by = Mode == MovementMode.FreeRoam ? midY : b.FeetY;
                return new PlayStep(
                    PlayOrder.MoveTo(mid - side * MeetGapArt * a.Scale, ay, false, PlayCue.Excited),
                    PlayOrder.MoveTo(mid + side * MeetGapArt * b.Scale, by, false, PlayCue.Excited), false);
            }
            case Stage.Meet:
            {
                var close = Distance(a, b) <= (2 * MeetGapArt + 24) * Math.Max(a.Scale, b.Scale);
                if (a.Ready && b.Ready && close) return Beat(a, b, now);
                if (now >= _stageEnds || (a.Ready && b.Ready)) return Finish(); // blocked or too slow: give up quietly
                return Wait();
            }
            case Stage.Fight:
            {
                if (!(a.Ready && b.Ready) && now < _stageEnds) return Wait();
                if (_beat < FightBeats.Count) return Beat(a, b, now);
                _stage = Stage.Done;
                if (FightWinner(A, _speciesA, B, _speciesB) is { } w)
                {
                    var winner = w == A ? a : b;
                    var loser = w == A ? b : a;
                    var proud = PlayOrder.Pose("happy", WinnerPoseSeconds, Face(winner, loser), PlayCue.Heart);
                    var run = FleeOrder(loser, winner, FightRunArt);
                    return w == A ? new PlayStep(proud, run, true) : new PlayStep(run, proud, true);
                }
                return new PlayStep(FleeOrder(a, b, FightRunArt), FleeOrder(b, a, FightRunArt), true);
            }
            default:
                return Finish();
        }
    }

    private PlayStep Beat(PlayActor a, PlayActor b, TimeSpan now)
    {
        var (anim, seconds) = FightBeats[_beat];
        var cue = _beat == 0 ? PlayCue.Exclaim : PlayCue.None;
        _beat++;
        _stage = Stage.Fight;
        _stageEnds = now + TimeSpan.FromSeconds(seconds + PoseSlackSeconds);
        return new PlayStep(PlayOrder.Pose(anim, seconds, Face(a, b), cue), PlayOrder.Pose(anim, seconds, Face(b, a), cue), false);
    }

    // ---------------------------------------------------------------- grooming

    private PlayStep Groom(PlayActor a, PlayActor b, TimeSpan now)
    {
        switch (_stage)
        {
            case Stage.Start:
            {
                _stage = Stage.Approach;
                _stageEnds = now + TimeSpan.FromSeconds(ApproachSeconds);
                var (x, y) = Beside(b, a, GroomGapArt);
                return new PlayStep(PlayOrder.MoveTo(x, y, false), PlayOrder.Pose("sit", ApproachSeconds, Face(b, a)), false);
            }
            case Stage.Approach:
            {
                var close = Distance(a, b) <= (GroomGapArt + 18) * a.Scale;
                if (a.Ready && close)
                {
                    _stage = Stage.Groom1;
                    _stageEnds = now + TimeSpan.FromSeconds(GroomFirstSeconds + PoseSlackSeconds);
                    return new PlayStep(PlayOrder.Pose("eat", GroomFirstSeconds, Face(a, b)),
                        PlayOrder.Pose("happy", GroomFirstSeconds, Face(b, a), PlayCue.Heart), false);
                }
                if (now >= _stageEnds || a.Ready) return Finish();
                return Wait();
            }
            case Stage.Groom1:
            {
                if (!(a.Ready && b.Ready) && now < _stageEnds) return Wait();
                _stage = Stage.Done;
                return new PlayStep(PlayOrder.Pose("eat", GroomSecondSeconds, Face(a, b)),
                    PlayOrder.Pose("happy", GroomSecondSeconds, Face(b, a), PlayCue.Heart), true);
            }
            default:
                return Finish();
        }
    }

    // ---------------------------------------------------------------- cuddle nap

    private PlayStep Cuddle(PlayActor a, PlayActor b, TimeSpan now)
    {
        if (!b.Asleep) return Finish(); // the sleeper woke up: nothing to cuddle
        switch (_stage)
        {
            case Stage.Start:
            {
                _stage = Stage.Approach;
                _stageEnds = now + TimeSpan.FromSeconds(CuddleApproachSeconds);
                var (x, y) = Beside(b, a, CuddleGapArt);
                return new PlayStep(PlayOrder.MoveTo(x, y, false), PlayOrder.Keep, false);
            }
            case Stage.Approach:
            {
                var close = Distance(a, b) <= (CuddleGapArt + 18) * a.Scale;
                if (a.Ready && close)
                {
                    _stage = Stage.Done;
                    var nap = CuddleNapMinSeconds + _rng.NextDouble() * (CuddleNapMaxSeconds - CuddleNapMinSeconds);
                    return new PlayStep(PlayOrder.Nap(nap, Face(a, b), PlayCue.Zz), PlayOrder.Nap(nap, Face(b, a), PlayCue.Zz), true);
                }
                if (now >= _stageEnds || a.Ready) return Finish();
                return Wait();
            }
            default:
                return Finish();
        }
    }

    // ---------------------------------------------------------------- helpers

    private PlayStep Finish()
    {
        _stage = Stage.Done;
        return PlayStep.End;
    }

    private static PlayStep Wait() => new(PlayOrder.Keep, PlayOrder.Keep, false);

    private static bool Finite(PlayActor p) => double.IsFinite(p.X) && double.IsFinite(p.FeetY) && double.IsFinite(p.Scale) && p.Scale > 0;

    /// <summary>-1 or +1: the way <paramref name="from"/> must face to look at <paramref name="to"/> (right when level).</summary>
    public static int Face(PlayActor from, PlayActor to) => to.X < from.X ? -1 : 1;

    /// <summary>Taskbar mode: horizontal distance (they share a floor); whole desktop: straight-line distance.</summary>
    public double Distance(PlayActor a, PlayActor b)
    {
        var dx = b.X - a.X;
        if (Mode != MovementMode.FreeRoam) return Math.Abs(dx);
        var dy = b.FeetY - a.FeetY;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>The spot <paramref name="gapArt"/> beside <paramref name="target"/>, on the mover's side (the mover's own floor in taskbar mode).</summary>
    public (double X, double FeetY) Beside(PlayActor target, PlayActor mover, double gapArt)
    {
        var side = mover.X >= target.X ? 1 : -1;
        var y = Mode == MovementMode.FreeRoam ? target.FeetY : mover.FeetY;
        return (target.X + side * gapArt * mover.Scale, y);
    }
}

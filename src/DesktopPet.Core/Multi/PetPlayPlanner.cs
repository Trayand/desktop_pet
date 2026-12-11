namespace DesktopPet.Core.Multi;

/// <summary>The interactions of "Pets play together". Bowl sharing is not picked here: it rides the bowl claim (<see cref="BowlShare"/>).</summary>
public enum PlayKind { Tag, PlayFight, Groom, CuddleNap }

/// <summary>
/// Read-only per-pet facts for the play rules. X is the body centre, FeetY the feet line (physical px), Scale the art-to-px
/// factor. Idle: awake and resting calmly with nothing else going on (the caller folds in held, hidden, paused, the house,
/// eating, peeks, reading naps, pranks and climbing). AsleepOutside: in an ordinary sleep or nap where it stands (never the
/// house). Sleepy: low energy.
/// </summary>
public readonly record struct PlayPet(
    int Id, HouseGuest Species, double X, double FeetY, double Scale, bool Idle, bool AsleepOutside = false, bool Sleepy = false)
{
    internal bool Finite => double.IsFinite(X) && double.IsFinite(FeetY) && double.IsFinite(Scale) && Scale > 0;
}

/// <summary>
/// Switches and context for one evaluation. Nothing starts unless the "Pets play together" switch and Expressive animations are
/// both on and the suppression input (a toy is out) is clear. Tag also needs the Chase setting, as the old pet chase did.
/// </summary>
public readonly record struct PetPlayGates(
    bool SwitchOn, bool Expressive, bool Suppressed, bool ChaseOn, ActivityLevel Activity, MovementMode Movement)
{
    public bool Open => SwitchOn && Expressive && !Suppressed;
}

/// <summary>A started interaction: <paramref name="A"/> starts it (chaser, groomer, the sleepy walker), <paramref name="B"/> is the partner.</summary>
public readonly record struct PlayPick(PlayKind Kind, int A, int B);

/// <summary>
/// Decides when two pets start playing and what they play. Pure: the caller supplies the time and a seeded random source, and
/// calls <see cref="Evaluate"/> from a tick that is already running (it never asks for a wakeup). Rules:
/// at most one evaluation every <see cref="EvalInterval"/>; a short gap after any interaction; each pair at most once every
/// <see cref="PairCooldown"/>; both pets fairly close (<see cref="NearArt"/>, same floor in taskbar mode); Calm offers only
/// grooming and the cuddle nap. Species flavour: the dog starts play most often, the cat grooms most, the hamster and the gecko
/// are groomed most; skin packs (Other) are neutral.
/// </summary>
public sealed class PetPlayPlanner
{
    public static readonly TimeSpan PairCooldown = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan EvalInterval = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan AfterAnyGap = TimeSpan.FromSeconds(20);

    /// <summary>"Fairly close": centre distance in art px (a pet is 64 art px wide), times the pet's scale.</summary>
    public const double NearArt = 360;

    /// <summary>Taskbar mode: feet lines within this many art px count as the same floor.</summary>
    public const double SameFloorTolArt = 4;

    public const double ChanceCalm = 0.08, ChanceNormal = 0.15, ChanceChaotic = 0.3, ChanceMax = 0.9;

    private readonly Random _rng;
    private readonly Dictionary<(int, int), TimeSpan> _lastPair = new();
    private TimeSpan? _lastEval;
    private TimeSpan? _lastEnd;

    public PetPlayPlanner(Random rng) => _rng = rng ?? throw new ArgumentNullException(nameof(rng));

    /// <summary>How eager a species is to start tag or a play-fight (also scales the start chance).</summary>
    public static double Eagerness(HouseGuest s) => s switch
    {
        HouseGuest.Dog => 2.0,
        HouseGuest.Hamster or HouseGuest.Gecko => 0.8,
        _ => 1.0,
    };

    /// <summary>How much a species likes to groom others.</summary>
    public static double GroomerWeight(HouseGuest s) => s switch
    {
        HouseGuest.Cat => 3.0,
        HouseGuest.Goose => 0.7,
        HouseGuest.Hamster or HouseGuest.Gecko => 0.6,
        _ => 1.0,
    };

    /// <summary>How often a species is the one being groomed.</summary>
    public static double GroomeeWeight(HouseGuest s) => s is HouseGuest.Hamster or HouseGuest.Gecko ? 2.0 : 1.0;

    public static double BaseChance(ActivityLevel level) => level switch
    {
        ActivityLevel.Calm => ChanceCalm,
        ActivityLevel.Chaotic => ChanceChaotic,
        _ => ChanceNormal,
    };

    /// <summary>True while the pair (either order) is in its 2-minute cooldown.</summary>
    public bool OnCooldown(int a, int b, TimeSpan now) =>
        _lastPair.TryGetValue(Key(a, b), out var t) && now - t < PairCooldown && now >= t;

    /// <summary>Starts the short gap after an interaction ends (or is cut short).</summary>
    public void NoteEnded(TimeSpan now) => _lastEnd = now;

    /// <summary>True when the two pets are close enough to start playing.</summary>
    public static bool Near(PlayPet a, PlayPet b, MovementMode mode)
    {
        if (!a.Finite || !b.Finite) return false;
        var scale = Math.Max(a.Scale, b.Scale);
        var dx = b.X - a.X;
        if (mode == MovementMode.FreeRoam)
        {
            var dy = b.FeetY - a.FeetY;
            return Math.Sqrt(dx * dx + dy * dy) <= NearArt * scale;
        }
        return Math.Abs(b.FeetY - a.FeetY) <= SameFloorTolArt * scale && Math.Abs(dx) <= NearArt * scale;
    }

    /// <summary>
    /// True when an evaluation at <paramref name="now"/> would look at the pets at all (the eval interval and the gap after an
    /// interaction have passed). Lets the caller skip building snapshots on the ticks in between.
    /// </summary>
    public bool Due(TimeSpan now) =>
        !(_lastEval is { } e && now >= e && now - e < EvalInterval) && !(_lastEnd is { } end && now >= end && now - end < AfterAnyGap);

    /// <summary>
    /// One evaluation. Returns the interaction to start now, or null. A returned pick starts the pair's cooldown at once.
    /// </summary>
    public PlayPick? Evaluate(IReadOnlyList<PlayPet> pets, PetPlayGates gates, TimeSpan now)
    {
        if (!gates.Open || pets is null || pets.Count < 2) return null;
        if (_lastEval is { } e && now >= e && now - e < EvalInterval) return null;
        _lastEval = now;
        if (_lastEnd is { } end && now >= end && now - end < AfterAnyGap) return null;

        var options = new List<(PlayPick Pick, double Weight)>();
        for (var i = 0; i < pets.Count; i++)
        for (var j = i + 1; j < pets.Count; j++)
        {
            var a = pets[i];
            var b = pets[j];
            if (a.Id == b.Id || !Near(a, b, gates.Movement) || OnCooldown(a.Id, b.Id, now)) continue;
            AddOptions(a, b, gates, options);
        }
        if (options.Count == 0) return null;

        double total = 0;
        foreach (var o in options) total += o.Weight;
        var roll = _rng.NextDouble() * total;
        var pick = options[^1].Pick;
        foreach (var o in options)
        {
            if (roll < o.Weight) { pick = o.Pick; break; }
            roll -= o.Weight;
        }

        var starter = Find(pets, pick.A);
        var eager = pick.Kind is PlayKind.Tag or PlayKind.PlayFight ? Eagerness(starter.Species) : 1.0;
        var chance = Math.Min(ChanceMax, BaseChance(gates.Activity) * eager);
        if (_rng.NextDouble() >= chance) return null;
        _lastPair[Key(pick.A, pick.B)] = now;
        return pick;
    }

    private static void AddOptions(PlayPet a, PlayPet b, PetPlayGates gates, List<(PlayPick, double)> options)
    {
        if (a.Idle && b.Idle)
        {
            if (gates.Activity != ActivityLevel.Calm)
            {
                if (gates.ChaseOn)
                {
                    options.Add((new PlayPick(PlayKind.Tag, a.Id, b.Id), 1.5 * Eagerness(a.Species)));
                    options.Add((new PlayPick(PlayKind.Tag, b.Id, a.Id), 1.5 * Eagerness(b.Species)));
                }
                options.Add((new PlayPick(PlayKind.PlayFight, a.Id, b.Id), 1.5 * Eagerness(a.Species)));
                options.Add((new PlayPick(PlayKind.PlayFight, b.Id, a.Id), 1.5 * Eagerness(b.Species)));
            }
            options.Add((new PlayPick(PlayKind.Groom, a.Id, b.Id), 1.5 * GroomerWeight(a.Species) * GroomeeWeight(b.Species)));
            options.Add((new PlayPick(PlayKind.Groom, b.Id, a.Id), 1.5 * GroomerWeight(b.Species) * GroomeeWeight(a.Species)));
        }
        if (a.Idle && a.Sleepy && b.AsleepOutside) options.Add((new PlayPick(PlayKind.CuddleNap, a.Id, b.Id), 6));
        if (b.Idle && b.Sleepy && a.AsleepOutside) options.Add((new PlayPick(PlayKind.CuddleNap, b.Id, a.Id), 6));
    }

    private static PlayPet Find(IReadOnlyList<PlayPet> pets, int id)
    {
        foreach (var p in pets) if (p.Id == id) return p;
        return default;
    }

    private static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);
}

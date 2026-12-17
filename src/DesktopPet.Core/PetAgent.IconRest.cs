namespace DesktopPet.Core;

/// <summary>
/// Whole-desktop "rest on an icon" (<see cref="IconRest"/>): sometimes a wander walks to a nearby desktop icon instead of a random
/// spot, and the pet then rests on it with an ordinary idle, sit or sleep of the usual length before it wanders on. Only in
/// <see cref="MovementMode.FreeRoam"/>; the platformer never asks for icons.
/// </summary>
public sealed partial class PetAgent
{
    private IconRestSpot? _iconRest;
    private bool _iconRestPending;

    /// <summary>
    /// Icons this pet may rest on, asked for only when a wander rolls an icon rest (so the caller can read the layout lazily and
    /// leave out icons other pets claimed). Null (the default) turns icon rests off.
    /// </summary>
    public Func<IReadOnlyList<IconRestSpot>>? IconRestSpots { get; set; }

    /// <summary>Share of wanders (0..1) that head for an icon when one is in reach.</summary>
    public double IconRestChance { get; set; } = IconRest.DefaultChance;

    /// <summary>The icon this pet is walking to or resting on (its claim); null otherwise.</summary>
    public string? IconRestKey => _iconRest is { } s && FreeRoaming
        && (_iconRestPending ? Phase is AgentPhase.Walking && HeadingFor(s) : Phase is AgentPhase.Resting && Near(s.Cx, s.FeetY))
        ? s.Key : null;

    /// <summary>True while the pet rests on an icon.</summary>
    public bool RestingOnIcon => !_iconRestPending && IconRestKey is not null;

    // Other paths (bowl wait, reactions) can start a move or a rest without a new choice; the claim only counts while the pet
    // is really heading for, or sitting at, its icon.
    private bool HeadingFor(IconRestSpot s) => _sim.FreeGoal is { } g && Math.Abs(g.Cx - s.Cx) < 1 && Math.Abs(g.FeetY - s.FeetY) < 1;

    private bool Near(double cx, double feetY) => Math.Abs(_sim.Cx - cx) < 1 && Math.Abs(_sim.FeetY - feetY) < 1;

    /// <summary>Counts arrivals on an icon (the caller logs a change; no icon name or position is kept here).</summary>
    public int IconRestCount { get; private set; }

    private void ClearIconRest()
    {
        _iconRest = null;
        _iconRestPending = false;
    }

    /// <summary>Rolls an icon rest for a walk; true when the pet now walks to an icon.</summary>
    private bool TryBeginIconRestWalk()
    {
        if (IconRestSpots is not { } source || !(IconRestChance > 0)) return false;
        if (_rng.NextDouble() >= IconRestChance) return false;
        if (IconRest.Pick(source(), _sim.World, _sim.Cx, _sim.FeetY, _sim.SizePx, _sim.Scale, _rng) is not { } spot) return false;
        _sim.SetWalkIntent(0);
        GoTo(spot.Cx, spot.FeetY, BehaviorSelector.WalkSpeedArt);
        _iconRest = spot;
        _iconRestPending = true;
        Phase = AgentPhase.Walking;
        SetAnim("walk");
        return true;
    }

    /// <summary>Arrived on the icon: an ordinary rest (idle, sit or sleep from the usual choice, usual length) right there.</summary>
    private void BeginIconRest()
    {
        _iconRestPending = false;
        _sim.SetWalkIntent(0);
        _save = true;
        IconRestCount++;
        EnterOrdinaryRest();
    }

    /// <summary>An ordinary rest on the spot (idle, sit or sleep from the usual choice, usual length): icon and window rests.</summary>
    private void EnterOrdinaryRest()
    {
        BehaviorPlan? rest = null;
        for (var i = 0; i < 20 && rest is null; i++)
        {
            var ctx = BuildContext();
            var p = PlanOverride is { } ov ? ov(ctx) : _selector.Next(ctx);
            if (p.Kind is Behavior.Idle or Behavior.Sit or Behavior.Sleep) rest = p;
        }
        var plan = rest ?? new BehaviorPlan(Behavior.Sit, 0, 0, TimeSpan.FromSeconds(4 + _rng.NextDouble() * 6));
        _previous = plan.Kind;
        EnterRest(plan.Kind switch { Behavior.Sit => "sit", Behavior.Sleep => "sleep", _ => "idle" }, plan.Duration.TotalSeconds);
    }
}

namespace DesktopPet.Core;

/// <summary>
/// Whole-desktop "rest on a window" (<see cref="WindowRest"/>): sometimes a wander walks to the top edge of an open window on the
/// pet's monitor instead of a random spot, and the pet rests there standing on the edge with an ordinary idle, sit or sleep of the
/// usual length before it wanders on. The window tops are the ones the simulation's world already holds (no extra reads). Only in
/// <see cref="MovementMode.FreeRoam"/>; there is no gravity, so when the window goes away the rest simply ends.
/// </summary>
public sealed partial class PetAgent
{
    private WindowRestSpot? _windowRest;
    private bool _windowRestPending;

    /// <summary>
    /// The spots other pets are heading for or resting on, asked for only when a wander rolls a window rest. Null (the default)
    /// turns window rests off.
    /// </summary>
    public Func<IEnumerable<WindowRestSpot>>? WindowRestTakenByOthers { get; set; }

    /// <summary>Share of wanders (0..1) that head for a window top when one is in reach.</summary>
    public double WindowRestChance { get; set; } = WindowRest.DefaultChance;

    /// <summary>The window spot this pet is walking to or resting on (its claim); null otherwise.</summary>
    public WindowRestSpot? WindowRestClaim => _windowRest is { } s && FreeRoaming
        && (_windowRestPending ? Phase is AgentPhase.Walking && HeadingFor(s.Cx, s.FeetY) : Phase is AgentPhase.Resting && Near(s.Cx, s.FeetY))
        ? s : null;

    /// <summary>True while the pet rests on a window top.</summary>
    public bool RestingOnWindow => !_windowRestPending && WindowRestClaim is not null;

    /// <summary>Counts arrivals on a window top (the caller logs a change; no window id or position is kept here).</summary>
    public int WindowRestCount { get; private set; }

    private bool HeadingFor(double cx, double feetY) =>
        _sim.FreeGoal is { } g && Math.Abs(g.Cx - cx) < 1 && Math.Abs(g.FeetY - feetY) < 1;

    private void ClearWindowRest()
    {
        _windowRest = null;
        _windowRestPending = false;
    }

    /// <summary>Rolls a window rest for a walk; true when the pet now walks to a window top.</summary>
    private bool TryBeginWindowRestWalk()
    {
        if (WindowRestTakenByOthers is not { } others || !(WindowRestChance > 0)) return false;
        if (_rng.NextDouble() >= WindowRestChance) return false;
        if (WindowRest.Pick(_sim.World.Surfaces, _sim.World, _sim.Cx, _sim.FeetY, _sim.SizePx, _sim.BodyWidthPx, _sim.Scale,
                others(), _rng) is not { } spot) return false;
        _sim.SetWalkIntent(0);
        var (anim, speed) = FreeGait(spot.FeetY);
        GoTo(spot.Cx, spot.FeetY, speed);
        _windowRest = spot;
        _windowRestPending = true;
        Phase = AgentPhase.Walking;
        SetAnim(anim);
        return true;
    }

    /// <summary>Arrived on the window top: an ordinary rest right there.</summary>
    private void BeginWindowRest()
    {
        _windowRestPending = false;
        _sim.SetWalkIntent(0);
        _save = true;
        WindowRestCount++;
        EnterOrdinaryRest();
    }

    /// <summary>
    /// Called after the window tops were re-read (the controller's existing, debounced refresh; no timer of its own). A window that
    /// no longer holds the spot (moved, resized, closed, minimized, covered there) ends the rest at the next tick, and the pet
    /// carries on from where it stands; a walk towards such a spot becomes a plain wander to that point.
    /// </summary>
    public void RevalidateWindowRest()
    {
        if (_windowRest is not { } spot) return;
        if (WindowRest.StillHolds(_sim.World.Surfaces, spot, _sim.BodyWidthPx)) return;
        var resting = RestingOnWindow;
        ClearWindowRest();
        if (resting && Activity == PetActivity.None) _restEnd = Math.Min(_restEnd, _now);
    }
}

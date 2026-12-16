using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>
/// 0.3.1: a click on the house, or food put out, also reaches a pet on another monitor (rule in <see cref="PropTravel"/>).
/// A call stays open until its pet can get there (it may be mid-jump or mid-game), then ends; nothing else ever moves a pet.
/// </summary>
public sealed partial class PetController
{
    private static readonly TimeSpan s_callTimeout = TimeSpan.FromSeconds(PetAgent.HomeRequestSeconds);

    private (int Id, TimeSpan Until)? _houseCall;
    private TimeSpan? _bowlCallUntil;

    private static bool CanAnswerCall(PetInstance p) =>
        !p._sleeping && !p._paused && !p._vis.IsHidden && !p._dragging && !p._drag.IsPressed && !p._gliding && !p._iconHold;

    private bool CanGetTo(PetInstance p, PropTarget prop) =>
        PropTravel.EntryPoint(_world, _movement, p._sim.Cx, p._sim.FeetY, prop, p._bodyWidthPx, p._size) is null;

    /// <summary>Moves a pet that cannot walk to <paramref name="prop"/> over to its monitor. False: try again later.</summary>
    private bool BringToProp(PetInstance p, PropTarget prop)
    {
        if (PropTravel.EntryPoint(_world, _movement, p._sim.Cx, p._sim.FeetY, prop, p._bodyWidthPx, p._size) is not { } at) return true;
        if (!CanAnswerCall(p) || p._sim.State != MotionState.Grounded || p.Agent.ToyPlay != ToyPlayStage.None
            || p.Agent.CursorPrank != CursorPrankStage.None) return false;
        p._sim.Place(at.Cx, at.FeetY);
        p.Agent.Reset();
        UpdateScaleFromAnchor(p);
        p.PresentView();
        return true;
    }

    /// <summary>Once per tick after the claim pass. With no open call this does nothing.</summary>
    private void TickPropCalls(TimeSpan now)
    {
        if (_houseCall is { } call)
        {
            if (now >= call.Until || FindPet(call.Id) is not { } p || _props?.HomeTarget is not { } home || BringToProp(p, home))
                _houseCall = null;
        }
        if (_bowlCallUntil is not { } until) return;
        if (now >= until || !_bowl.HasFood) { _bowlCallUntil = null; return; }
        // The claim pass chose who eats; that pet is the one to bring.
        if (_props?.BowlSpot is { } bowl && _claims.BowlClaimant is { } id && FindPet(id) is { } eater && BringToProp(eater, bowl))
            _bowlCallUntil = null;
    }
}

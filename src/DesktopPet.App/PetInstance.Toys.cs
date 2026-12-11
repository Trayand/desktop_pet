using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Toys;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>
/// Toys (0.3.0): the pet's side. The controller (PetController.Toys.cs) runs the games and gives each playing pet one order per
/// tick; this file turns an order into the agent's toy moves (PetAgent.Toys.cs) and the pet's little reactions (emote, mood).
/// Nothing here reads or moves the cursor.
/// </summary>
internal sealed partial class PetInstance
{
    /// <summary>Shown, awake, free, not handled by the user and able to take a toy order now.</summary>
    internal bool ToyFree => PrankUsable && Agent.ToyReady;

    /// <summary>The pet's body centre y (physical px).</summary>
    internal double ToyBodyY => _sim.FeetY - _size / 2.0;

    /// <summary>The mouth of the frame on screen (physical px); a body-based estimate when the frame has none.</summary>
    internal (double X, double Y) ToyMouth()
    {
        if (PrankMouthNow() is { } m) return (m.Point.X, m.Point.Y);
        var (fwd, up) = Agent.MouthOffset;
        return (_sim.Cx + (Agent.View.FacingLeft ? -fwd : fwd), _sim.FeetY - up);
    }

    internal ToyPetInfo ToyInfo(bool treatComing) =>
        new(Id, _sim.Cx, _sim.FeetY, _bodyWidthPx, Agent.View.FacingLeft, _needs.Current.Hunger, ToyFree, treatComing);

    /// <summary>Runs (mouthAt: the mouth goes to the point) or follows (feet) toward a toy point.</summary>
    internal void ToyGo(double x, double y, bool mouthAt, bool run) => Agent.ToyMoveTo(x, y, mouthAt, run);

    internal void ToyLook(int dir, string anim = "idle") => Agent.ToyWatch(dir, anim);

    internal void ToyStop() => Agent.EndToyPlay();

    /// <summary>A pounce at the laser dot: an excited mood; true when the pet actually pounced.</summary>
    internal bool ToyPounceAt(int dir, TimeSpan now)
    {
        if (!Agent.ToyPounce(dir)) return false;
        _expr.NoteMood(Emotion.Excited, now, ExpressionTuning.PounceExcitedFor);
        return true;
    }

    /// <summary>The pet won the race: a quick "!" and an excited mood while it carries the ball.</summary>
    internal void ToyGotBall(TimeSpan now)
    {
        _fx.ShowEmote(Emote.Exclaim, now, TimeSpan.FromSeconds(0.8));
        _expr.NoteMood(Emotion.Excited, now, TimeSpan.FromSeconds(6));
    }

    /// <summary>The ball is back by the user: a heart and a happy mood.</summary>
    internal void ToyBroughtBall(TimeSpan now)
    {
        _fx.ShowEmote(Emote.Heart, now, TimeSpan.FromSeconds(1.2));
        _expr.NoteMood(Emotion.Happy, now, TimeSpan.FromSeconds(8));
    }

    /// <summary>A treat is on its way down: the pet waits for it, excited.</summary>
    internal void ToyAwaitTreat(double treatX, TimeSpan now)
    {
        Agent.ToyWatch(treatX < _sim.Cx ? -1 : 1, "idle");
        _expr.NoteMood(Emotion.Excited, now, TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Caught the treat: the eat pose, then happy. Hunger eases a little (<see cref="NeedsTracker.Snack"/>; the bowl is untouched)
    /// and happiness rises through the ordinary petting allowance.
    /// </summary>
    internal void ToyEatTreat(TimeSpan now)
    {
        Agent.ToyEat();
        _needs.Snack();
        _needs.Pet(DateTimeOffset.UtcNow);
        _needsDirty = true;
        _expr.NoteMood(Emotion.Happy, now, TimeSpan.FromSeconds(10));
        _fx.ShowEmote(Emote.Heart, now, TimeSpan.FromSeconds(1.5));
    }
}

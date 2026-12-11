using DesktopPet.Core.Expression;
using DesktopPet.Core.Settings;

namespace DesktopPet.App;

/// <summary>
/// 0.2.0 sounds: the pet's side. One-line hooks called from the existing handlers; the controller
/// (PetController.Sounds.cs) picks the species voice, applies the silence gates and the minimum gap, and plays.
/// </summary>
internal sealed partial class PetInstance
{
    /// <summary>The pet was just picked up (a drag started).</summary>
    private void SoundPickUp() => PlayCue(SoundCue.PickUp);

    /// <summary>The pet landed this tick: a soft thud, a louder and longer one for a hard landing, nothing for a tiny hop.</summary>
    private void SoundLanding(double impactArtPxPerS)
    {
        if (PetVoices.ForLanding(impactArtPxPerS, ExpressionTuning.ImpactHardArtPxPerS) is { } cue) PlayCue(cue);
    }

    /// <summary>The user came back from away: the species greeting.</summary>
    private void SoundWelcome() => PlayCue(SoundCue.Welcome);

    /// <summary>The cursor prank grab: the pet caught the cursor.</summary>
    private void SoundPrankGrab() => PlayCue(SoundCue.PrankGrab);

    /// <summary>The cursor chase ended in a pounce.</summary>
    private void SoundChaseCatch() => PlayCue(SoundCue.ChaseCatch);

    /// <summary>A happy heart emote (only the goose has a sound for it: a honk).</summary>
    private void SoundHappy() => PlayCue(SoundCue.Happy);
}

using DesktopPet.Core;
using DesktopPet.Core.Settings;

namespace DesktopPet.App;

/// <summary>
/// ADR 0015: the floating balloon house needs to know where the pets are (a pet close by pops it). Pets on the floor or a
/// window top, and pets walking home, count by horizontal distance (they cannot reach the sky); free-roaming and carried
/// pets by the 2D distance. Hidden and sleeping pets do not count. Nothing runs while the setting is off.
/// </summary>
public sealed partial class PetController
{
    private readonly List<BalloonPet> _balloonPets = new();

    /// <summary>Once per tick, before the props step.</summary>
    private void TickBalloonPets()
    {
        if (_props is not { BalloonsOn: true } props) return;
        _balloonPets.Clear();
        foreach (var p in _pets)
        {
            if (p._sleeping || p._vis.IsHidden) continue;
            var alongGround = !p._dragging && (!p._agent.FreeRoaming || p._agent.HeadingHome);
            _balloonPets.Add(new BalloonPet(p._sim.Cx, p._sim.FeetY - p._size / 2.0, alongGround));
        }
        props.NotePets(_balloonPets);
    }

    /// <summary>The pop: an existing tone, through the usual sound gates (off, fullscreen, paused, locked, remote).</summary>
    private void OnBalloonsPopped() => PlayTone(ToneKind.Bubble);
}

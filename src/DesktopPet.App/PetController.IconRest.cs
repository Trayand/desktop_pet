using DesktopPet.Core;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Shell;

namespace DesktopPet.App;

/// <summary>
/// Whole desktop: icons a pet may rest on (<see cref="IconRest"/>). Read-only: the same reader and health budget as icon play,
/// asked only when a pet's wander rolls an icon rest (the platformer never asks), and at most once per
/// <see cref="IconRest.ReadInterval"/>; nothing runs while pets rest, so idle CPU is unchanged. No icon name or position is logged.
/// </summary>
public sealed partial class PetController
{
    private DesktopSnapshot? _iconRestSnap;
    private TimeSpan? _iconRestReadAt;

    /// <summary>Idempotent: gives the pet its icon source once. Rest-only diagnostics (no icon play) get none.</summary>
    private void WireIconRest(PetInstance p)
    {
        if (_iconPlay is null || p.Agent.IconRestSpots is not null) return;
        p.Agent.IconRestSpots = () => IconRestSpotsFor(p);
    }

    private IReadOnlyList<IconRestSpot> IconRestSpotsFor(PetInstance p)
    {
        try
        {
            if (_disposed || _iconPlay is null) return Array.Empty<IconRestSpot>();
            var now = _proc.Elapsed;
            if (_iconRestReadAt is not { } at || now - at >= IconRest.ReadInterval)
            {
                _iconRestReadAt = now;
                if (_iconPlay.Health.CanAttempt())
                {
                    var r = _shell.ReadSnapshot();
                    _iconPlay.Health.Report(r);
                    if (_iconPlay.Health.NeedsInvalidate) _shell.Invalidate();
                    _iconRestSnap = r.Ok ? r.Snapshot : null;
                }
                else
                {
                    _iconRestSnap = null;
                }
            }
            var spots = IconRest.FromSnapshot(_iconRestSnap, p._scale);
            return spots.Count == 0 ? spots : IconRest.Unclaimed(spots, _pets.Where(q => !ReferenceEquals(q, p)).Select(q => q.Agent.IconRestKey));
        }
        catch (Exception ex)
        {
            LogOnce("Icon rest read failed", ex);
            return Array.Empty<IconRestSpot>();
        }
    }
}

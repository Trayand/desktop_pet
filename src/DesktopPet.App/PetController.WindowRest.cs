using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>
/// Whole desktop: window tops a pet may rest on (<see cref="WindowRest"/>, ADR 0011). Nothing is read here: the pet picks from the
/// window tops its world already holds (the same cached, debounced enumeration the Taskbar-and-windows mode uses, which leaves out
/// this process's own windows), and this only tells it which spots the other pets claimed. No timer, no wakeup, no title read,
/// and no window id or position is logged.
/// </summary>
public sealed partial class PetController
{
    /// <summary>Idempotent: gives the pet its view of the other pets' window-rest claims once.</summary>
    private void WireWindowRest(PetInstance p)
    {
        if (p.Agent.WindowRestTakenByOthers is not null) return;
        p.Agent.WindowRestTakenByOthers = () => WindowRestClaimsBesides(p);
    }

    private IEnumerable<WindowRestSpot> WindowRestClaimsBesides(PetInstance p)
    {
        var list = new List<WindowRestSpot>();
        foreach (var q in _pets)
        {
            if (ReferenceEquals(q, p)) continue;
            if (q.Agent.WindowRestClaim is { } c) list.Add(c);
            if (q.Agent.PerchClaim is { } perch) list.Add(perch); // ADR 0023
        }
        return list;
    }
}

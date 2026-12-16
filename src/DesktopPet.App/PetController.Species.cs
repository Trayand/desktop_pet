using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>0.4.0: gives each pet its species' habits (<see cref="SpeciesTraits"/>).</summary>
public sealed partial class PetController
{
    private bool _traitsStale = true;
    private int _traitsHour = -1;

    /// <summary>Once per tick: nothing happens unless a pet or skin changed, or the hour did (the owl's day and night).</summary>
    private void TickSpecies()
    {
        var hour = DateTime.Now.Hour;
        if (!_traitsStale && hour == _traitsHour) return;
        _traitsStale = false;
        _traitsHour = hour;
        foreach (var p in _pets) p.Agent.SetSpecies(SpeciesTraits.For(SpeciesOf(p.Id), hour));
    }
}

using System.Text.RegularExpressions;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Phase 11 D-01/D-27: PetLimits.MaxPets follows the spike record (3 when the spike is deferred).</summary>
public class MaxPetsSpikeTests
{
    private static string? SpikeText()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln")))
            {
                var f = Path.Combine(dir.FullName, ".planning", "phases", "11-multiple-pets", "11-SPIKE.md");
                return File.Exists(f) ? File.ReadAllText(f) : null;
            }
            dir = dir.Parent;
        }
        return null;
    }

    [Fact]
    public void MaxPets_is_within_the_hard_ceiling()
    {
        PetLimits.MaxPets.ShouldBeGreaterThanOrEqualTo(1);
        PetLimits.MaxPets.ShouldBeLessThanOrEqualTo(PetLimits.HardCeiling);
        PetLimits.HardCeiling.ShouldBe(5);
    }

    [Fact]
    public void MaxPets_matches_the_spike_record_and_is_3_when_deferred()
    {
        var text = SpikeText();
        if (text is null) return;
        var max = Regex.Match(text, @"^MaxPets:\s*(\d+)\s*$", RegexOptions.Multiline);
        max.Success.ShouldBeTrue();
        int.Parse(max.Groups[1].Value).ShouldBe(PetLimits.MaxPets);
        if (Regex.IsMatch(text, @"^Status:\s*deferred\s*$", RegexOptions.Multiline))
            PetLimits.MaxPets.ShouldBe(3);
    }

    [Fact]
    public void Spike_record_never_claims_SC4_MET()
    {
        var text = SpikeText();
        if (text is null) return;
        Regex.Matches(text, @"^SC4:", RegexOptions.Multiline).Count.ShouldBe(1);
        text.ShouldNotContain("SC4: MET");
    }

    [Fact]
    public void DefaultCount_stays_one() => PetLimits.DefaultCount.ShouldBe(1);
}

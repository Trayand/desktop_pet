using DesktopPet.Core.Packs;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>D-26 with the shipped species: four species together, and every MaxPets-sized mix of all five, stay inside the 96 MiB frame budget.</summary>
public class BuiltInPetsBudgetTests
{
    private const long MiB = 1024 * 1024;

    private static LoadedPack Load(string folder)
    {
        var assets = Path.Combine(PackFixtures.RepoRoot(), "assets");
        var cat = Path.Combine(assets, "builtin-pack-v3");
        var r = folder == "builtin-pack-v3" ? PackLoader.Load(cat, null) : PackLoader.Load(cat, Path.Combine(assets, folder));
        r.RejectedPackName.ShouldBeNull();
        return r.Pack!;
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(3.0)] // 150 % pet size on a 200 % display
    public void Four_pets_of_different_species_fit_the_shared_budget_without_evicting(double scale)
    {
        var budget = FrameBudgetPolicy.PerCacheBytes(4);
        long total = 0;
        foreach (var folder in new[] { "builtin-pack-v3", "builtin-pack-hamster", "builtin-pack-dog", "builtin-pack-gecko" })
        {
            var pack = Load(folder);
            var cache = new FrameCache(pack, new FrameCacheOptions(ByteBudget: budget));
            cache.Preload(scale);
            foreach (var (name, count) in pack.FrameCounts)
                for (var i = 0; i < count; i++) cache.Get(name, i, false, scale);
            cache.EvictionCount.ShouldBe(0, folder);
            cache.ResidentBytes.ShouldBeLessThanOrEqualTo(budget, folder);
            total += cache.ResidentBytes;
        }
        total.ShouldBeLessThanOrEqualTo(FrameBudgetPolicy.TotalBytes);
        if (scale >= 3) total.ShouldBeGreaterThan(10 * MiB); // the check really decoded every frame at the large scale
    }

    private static readonly string[] AllSpecies =
        ["builtin-pack-v3", "builtin-pack-hamster", "builtin-pack-dog", "builtin-pack-gecko", "builtin-pack-goose",
         "builtin-pack-pig", "builtin-pack-elephant", "builtin-pack-turtle", "builtin-pack-duck", "builtin-pack-rabbit",
         "builtin-pack-frog", "builtin-pack-penguin", "builtin-pack-owl",
         "builtin-pack-fox", "builtin-pack-redpanda", "builtin-pack-panda", "builtin-pack-monkey", "builtin-pack-capybara",
         "builtin-pack-hedgehog", "builtin-pack-sheep", "builtin-pack-otter", "builtin-pack-axolotl", "builtin-pack-dragon", "builtin-pack-snake"];

    /// <summary>Every species fully decoded at <paramref name="scale"/> under <paramref name="budget"/>: no eviction, resident bytes per species.</summary>
    private static Dictionary<string, long> ResidentPerSpecies(long budget, double scale)
    {
        var resident = new Dictionary<string, long>();
        foreach (var folder in AllSpecies)
        {
            var pack = Load(folder);
            var cache = new FrameCache(pack, new FrameCacheOptions(ByteBudget: budget));
            cache.Preload(scale);
            foreach (var (name, count) in pack.FrameCounts)
                for (var i = 0; i < count; i++) cache.Get(name, i, false, scale);
            cache.EvictionCount.ShouldBe(0, folder);
            cache.ResidentBytes.ShouldBeLessThanOrEqualTo(budget, folder);
            resident[folder] = cache.ResidentBytes;
        }
        return resident;
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(3.0)] // 150 % pet size on a 200 % display
    public void Every_combination_of_MaxPets_species_fits_the_shared_budget_without_evicting(double scale)
    {
        // The roster never has more than MaxPets pets out, so every MaxPets-sized mix of the shipped species must fit.
        var n = DesktopPet.Core.Persistence.PetLimits.MaxPets;
        n.ShouldBeLessThanOrEqualTo(AllSpecies.Length);
        var resident = ResidentPerSpecies(FrameBudgetPolicy.PerCacheBytes(n), scale);
        var combos = 0;
        foreach (var combo in Combinations(AllSpecies, n))
        {
            combo.Sum(f => resident[f]).ShouldBeLessThanOrEqualTo(FrameBudgetPolicy.TotalBytes, string.Join(",", combo));
            combos++;
        }
        combos.ShouldBeGreaterThan(0);
        if (scale >= 3) resident.Values.Max().ShouldBeGreaterThan(3 * MiB); // the check really decoded every frame at the large scale
    }

    private static IEnumerable<string[]> Combinations(string[] items, int k, int start = 0)
    {
        if (k == 0) { yield return []; yield break; }
        for (var i = start; i <= items.Length - k; i++)
            foreach (var rest in Combinations(items, k - 1, i + 1))
                yield return [items[i], .. rest];
    }
}

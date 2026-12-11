using DesktopPet.Core.Packs;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>D-26 with the shipped species: a cat, a hamster, a dog and a gecko together stay inside the 96 MiB frame budget.</summary>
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
}

using DesktopPet.Core.Packs;
using DesktopPet.Platform.Windows;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class FrameCacheBudgetTests
{
    private static string PackDir => Path.Combine(AppContext.BaseDirectory, "assets", "builtin-pack");

    private static LoadedPack BuiltIn()
    {
        var result = PackValidator.Validate(PackDir);
        result.IsValid.ShouldBeTrue();
        return new LoadedPack(PackDir, "Calico", result.Manifest!, true, result.FrameCounts);
    }

    private const int Side = 128;
    private const int Frames = 16; // 16 x 128 = 2048 = PackLimits.MaxSheetWidth
    private const int Anims = 32;  // PackLimits.MaxAnimations

    /// <summary>32 animations x 16 frames at 128 px, every frame has unique pixels so nothing dedupes.</summary>
    private static (LoadedPack Pack, string Dir) WorstCasePack()
    {
        var dir = Path.Combine(Path.GetTempPath(), "budget_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var anims = new Dictionary<string, AnimationDef>();
        var counts = new Dictionary<string, int>();
        string[] names = ["idle", "walk", "held", .. Enumerable.Range(0, Anims - 3).Select(i => "a" + i)];
        for (var a = 0; a < names.Length; a++)
        {
            using var bmp = new SKBitmap(new SKImageInfo(Side * Frames, Side, SKColorType.Bgra8888, SKAlphaType.Premul));
            for (var f = 0; f < Frames; f++)
            {
                var color = new SKColor((byte)(10 + a * 7), (byte)(10 + f * 13), (byte)(200 - a), 255);
                var ox = f * Side + 4 + (a % 8) * 8;
                for (var y = 8 + f; y < 24 + f; y++)
                    for (var x = ox; x < ox + 16; x++)
                        bmp.SetPixel(x, y, color);
            }
            using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
            var file = names[a] + ".png";
            File.WriteAllBytes(Path.Combine(dir, file), data.ToArray());
            anims[names[a]] = new AnimationDef(file, 8);
            counts[names[a]] = Frames;
        }
        var manifest = new PackManifest(1, Side, Side, anims);
        return (new LoadedPack(dir, "Worst", manifest, false, counts), dir);
    }

    [Fact]
    public void Defaults_Are40MiB_AndFlipOnPresent_PerSpike()
    {
        var o = new FrameCacheOptions();
        o.ByteBudget.ShouldBe(40L * 1024 * 1024);
        o.FlipOnPresent.ShouldBeTrue(); // 09-SPIKE.md: FLIP_ON_PRESENT: YES
        FrameCache.MaxScales.ShouldBe(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Preload_DecodesOnlyUnmirroredRequiredStrips_AndMirrorDecodesNothingMore(bool flipOnPresent)
    {
        var c = new FrameCache(BuiltIn(), new FrameCacheOptions(FlipOnPresent: flipOnPresent));
        c.Preload(2.0);
        c.DecodeCount.ShouldBe(3);
        foreach (var name in PackLimits.RequiredAnimations)
            for (var i = 0; i < c.FrameCount(name); i++)
                c.Get(name, i, true, 2.0).Width.ShouldBe(128);
        c.DecodeCount.ShouldBe(3);
    }

    [Fact]
    public void Dedupe_BuiltInIdle_CostsThreeBuffers_AndSharesReferences()
    {
        var c = new FrameCache(BuiltIn());
        var frames = Enumerable.Range(0, c.FrameCount("idle")).Select(i => c.Get("idle", i, false, 2.0)).ToArray();
        frames.Distinct().Count().ShouldBe(3);
        c.ResidentBytes.ShouldBe(3L * 128 * 128 * 4);
        c.Get("idle", 0, false, 2.0).ShouldBeSameAs(c.Get("idle", 1, false, 2.0));
    }

    [Fact]
    public void LazyMirror_StoredUnderBudget_AndPixelIdenticalToLoadTimeMirror()
    {
        var c = new FrameCache(BuiltIn(), new FrameCacheOptions(FlipOnPresent: false));
        c.Preload(2.0);
        var before = c.ResidentBytes;
        var expected = FrameLoader.LoadStrip(Path.Combine(PackDir, "walk.png"), 64, 64, 6, 2.0, true);
        for (var i = 0; i < 6; i++)
        {
            var m = c.Get("walk", i, true, 2.0);
            m.Bgra.ShouldBe(expected[i].Bgra);
            m.OpaqueBounds.ShouldBe(expected[i].OpaqueBounds);
        }
        c.DecodeCount.ShouldBe(3);
        c.ResidentBytes.ShouldBeGreaterThan(before); // stored mirror
        c.Get("walk", 2, true, 2.0).ShouldBeSameAs(c.Get("walk", 2, true, 2.0));
    }

    [Fact]
    public void FlipOnPresent_StoresNoMirror_AndMemoizesOneEntry()
    {
        var c = new FrameCache(BuiltIn(), new FrameCacheOptions(FlipOnPresent: true));
        c.Get("walk", 1, false, 2.0);
        var before = c.ResidentBytes;
        var a = c.Get("walk", 1, true, 2.0);
        var b = c.Get("walk", 1, true, 2.0);
        b.ShouldBeSameAs(a);
        c.ResidentBytes.ShouldBe(before);
        c.Get("walk", 2, true, 2.0).ShouldNotBeSameAs(a);
    }

    [Fact]
    public void RepeatedGets_AtFixedScale_AddZeroDecodes()
    {
        var c = new FrameCache(BuiltIn());
        c.Get("idle", 3, false, 2.0);
        var decodes = c.DecodeCount;
        for (var i = 0; i < 1000; i++) c.Get("idle", i % 17, i % 2 == 0, 2.0);
        c.DecodeCount.ShouldBe(decodes);
        c.EvictionCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorstCasePack_NeverExceedsBudget_AtOneTwoThreeX_AndPinnedStaysResident(bool flipOnPresent)
    {
        var (pack, dir) = WorstCasePack();
        try
        {
            var options = new FrameCacheOptions(FlipOnPresent: flipOnPresent);
            var c = new FrameCache(pack, options);
            foreach (var scale in new[] { 1.0, 2.0, 3.0 })
            {
                c.Preload(scale);
                var decodesAfterPreload = c.DecodeCount;
                var evictedBefore = c.EvictionCount;
                foreach (var name in pack.Manifest.Animations.Keys)
                    for (var i = 0; i < Frames; i += 5)
                    {
                        c.Get(name, i, i % 2 == 1, scale);
                        c.ResidentBytes.ShouldBeLessThanOrEqualTo(options.ByteBudget);
                    }
                if (scale >= 2.0) c.EvictionCount.ShouldBeGreaterThan(evictedBefore);

                // pinned required strips of the current scale were never evicted: no new decode for them
                var decodes = c.DecodeCount;
                foreach (var name in PackLimits.RequiredAnimations) c.Get(name, 0, false, scale);
                c.DecodeCount.ShouldBe(decodes);
                decodesAfterPreload.ShouldBeGreaterThanOrEqualTo(3);
            }
            c.CachedScaleCount.ShouldBeLessThanOrEqualTo(FrameCache.MaxScales);
        }
        finally { Directory.Delete(dir, true); }
    }

    private static string CandidateDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return Path.Combine(dir.FullName, "assets", "builtin-pack-v2");
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    /// <summary>09-16 (D-16/D-17/D-33): the real candidate pack, resolved from the repo root, stays inside the 40 MiB budget at 1x/2x/3x.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CandidatePackV2_CyclingEveryAnimation_StaysInside40MiB_AtOneTwoThreeX(bool flipOnPresent)
    {
        var dir = CandidateDir();
        var result = PackValidator.Validate(dir);
        result.Problems.ShouldBeEmpty();
        var pack = new LoadedPack(dir, "Calico", result.Manifest!, false, result.FrameCounts);
        var options = new FrameCacheOptions(FlipOnPresent: flipOnPresent);
        var c = new FrameCache(pack, options);
        var strips = pack.Manifest.Animations.Keys.ToList();
        strips.Count.ShouldBe(32);

        foreach (var scale in new[] { 1.0, 2.0, 3.0 })
        {
            var decodesBefore = c.DecodeCount;
            foreach (var name in strips)
                for (var i = 0; i < c.FrameCount(name); i++)
                {
                    c.Get(name, i, false, scale);
                    c.Get(name, i, true, scale);
                    c.ResidentBytes.ShouldBeLessThanOrEqualTo(options.ByteBudget + PinnedBytes(c, pack, scale));
                }
            // one disk decode per distinct unmirrored strip touched at this scale (mirrors never decode from disk)
            (c.DecodeCount - decodesBefore).ShouldBe(strips.Count);
            // non-pinned resident bytes (09-08 invariant) are inside the budget
            (c.ResidentBytes - PinnedBytes(c, pack, scale)).ShouldBeLessThanOrEqualTo(options.ByteBudget);
            // cycling again adds no decode
            var decodes = c.DecodeCount;
            foreach (var name in strips) c.Get(name, 0, false, scale);
            c.DecodeCount.ShouldBe(decodes);
        }
        c.CachedScaleCount.ShouldBeLessThanOrEqualTo(FrameCache.MaxScales);
    }

    // Unique bytes of the pinned (required, unmirrored, current-scale) strips, counting shared frames once.
    private static long PinnedBytes(FrameCache c, LoadedPack pack, double scale)
    {
        var seen = new HashSet<FrameBuffer>(ReferenceEqualityComparer.Instance);
        long bytes = 0;
        foreach (var name in PackLimits.RequiredAnimations)
            for (var i = 0; i < pack.FrameCounts[name]; i++)
            {
                var f = c.Get(name, i, false, scale);
                if (seen.Add(f)) bytes += f.Bgra.Length;
            }
        return bytes;
    }

    [Fact]
    public void ThirdScale_EvictsLeastRecentlyUsedScale()
    {
        var c = new FrameCache(BuiltIn());
        var s1 = c.Get("idle", 0, false, 1.0);
        var s2 = c.Get("idle", 0, false, 2.0);
        c.Get("idle", 0, false, 1.0).ShouldBeSameAs(s1);
        c.Get("idle", 0, false, 3.0);
        c.CachedScaleCount.ShouldBe(2);
        c.Get("idle", 0, false, 1.0).ShouldBeSameAs(s1);
        c.Get("idle", 0, false, 2.0).ShouldNotBeSameAs(s2);
        c.CachedScaleCount.ShouldBe(2);
    }

    [Fact]
    public void Eviction_NeverChangesPixels_AlphaStaysBinary()
    {
        var (pack, dir) = WorstCasePack();
        try
        {
            var c = new FrameCache(pack, new FrameCacheOptions(ByteBudget: 8L * 1024 * 1024, FlipOnPresent: false));
            var first = c.Get("a0", 5, false, 2.0).Bgra.ToArray();
            foreach (var name in pack.Manifest.Animations.Keys) c.Get(name, 0, false, 2.0);
            c.EvictionCount.ShouldBeGreaterThan(0);
            var again = c.Get("a0", 5, false, 2.0);
            again.Bgra.ShouldBe(first);
            for (var i = 3; i < again.Bgra.Length; i += 4) (again.Bgra[i] == 0 || again.Bgra[i] == 255).ShouldBeTrue();
        }
        finally { Directory.Delete(dir, true); }
    }
}

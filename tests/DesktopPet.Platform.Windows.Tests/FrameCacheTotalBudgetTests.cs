using System.Text.RegularExpressions;
using DesktopPet.Core.Packs;
using DesktopPet.Platform.Windows;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>11-07 (D-26): total frame memory cap across pets, shrinkable per-cache budget, and the pinned thread model.</summary>
public class FrameCacheTotalBudgetTests
{
    private const long MiB = 1024 * 1024;
    private const int Side = 128;
    private const int Frames = 16;
    private const int Anims = 32;

    private static (LoadedPack Pack, string Dir) WorstCasePack()
    {
        var dir = PackFixtures.NewTempDir();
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
        return (new LoadedPack(dir, "Worst", new PackManifest(1, Side, Side, anims), false, counts), dir);
    }

    private static void FillAll(FrameCache c, LoadedPack pack, double scale)
    {
        c.Preload(scale);
        foreach (var name in pack.Manifest.Animations.Keys) c.Get(name, 0, false, scale);
    }

    [Fact]
    public void Policy_OnePetKeeps40MiB_AndSumNeverExceedsTotal()
    {
        FrameBudgetPolicy.TotalBytes.ShouldBe(160 * MiB);
        FrameBudgetPolicy.PerCacheBytes(1).ShouldBe(40 * MiB);
        FrameBudgetPolicy.PerCacheBytes(0).ShouldBe(FrameBudgetPolicy.PerCacheBytes(1));
        FrameBudgetPolicy.PerCacheBytes(5).ShouldBe(32 * MiB);
        for (var n = 1; n <= 5; n++)
            (FrameBudgetPolicy.PerCacheBytes(n) * n).ShouldBeLessThanOrEqualTo(FrameBudgetPolicy.TotalBytes);
    }

    [Fact]
    public void SetByteBudget_Smaller_EvictsDownToBudget_ExceptPinned()
    {
        var (pack, dir) = WorstCasePack();
        try
        {
            var c = new FrameCache(pack, new FrameCacheOptions(FlipOnPresent: false));
            FillAll(c, pack, 2.0);
            var before = c.ResidentBytes;
            var evictions = c.EvictionCount;
            before.ShouldBeGreaterThan(8 * MiB);

            c.SetByteBudget(8 * MiB);

            c.EvictionCount.ShouldBeGreaterThan(evictions);
            c.ResidentBytes.ShouldBeLessThan(before);
            // Pinned strips (idle, walk, held at the current scale) are the documented exception.
            var decodes = c.DecodeCount;
            long pinned = 0;
            var seen = new HashSet<FrameBuffer>(ReferenceEqualityComparer.Instance);
            foreach (var name in PackLimits.RequiredAnimations)
                for (var i = 0; i < Frames; i++)
                {
                    var f = c.Get(name, i, false, 2.0);
                    if (seen.Add(f)) pinned += f.Bgra.Length;
                }
            c.DecodeCount.ShouldBe(decodes); // pinned strips stayed resident
            c.ResidentBytes.ShouldBeLessThanOrEqualTo(Math.Max(8 * MiB, pinned));
        }
        finally { PackFixtures.Delete(dir); }
    }

    [Fact]
    public void SetByteBudget_Larger_ChangesNothing_AndNeverThrows()
    {
        var (pack, dir) = WorstCasePack();
        try
        {
            var c = new FrameCache(pack, new FrameCacheOptions(ByteBudget: 8 * MiB, FlipOnPresent: false));
            FillAll(c, pack, 2.0);
            var resident = c.ResidentBytes;
            var evictions = c.EvictionCount;
            var first = c.Get("idle", 0, false, 2.0);

            c.SetByteBudget(40 * MiB);
            c.SetByteBudget(0);   // clamped, must not throw
            c.SetByteBudget(-5);
            c.SetByteBudget(40 * MiB);

            c.Get("idle", 0, false, 2.0).ShouldBeSameAs(first);
            c.ResidentBytes.ShouldBeLessThanOrEqualTo(resident);
            c.EvictionCount.ShouldBeGreaterThanOrEqualTo(evictions);

            var c2 = new FrameCache(pack, new FrameCacheOptions(ByteBudget: 8 * MiB, FlipOnPresent: false));
            FillAll(c2, pack, 2.0);
            var r2 = c2.ResidentBytes;
            var e2 = c2.EvictionCount;
            c2.SetByteBudget(40 * MiB);
            c2.ResidentBytes.ShouldBe(r2);
            c2.EvictionCount.ShouldBe(e2);
        }
        finally { PackFixtures.Delete(dir); }
    }

    // ---- Thread-model pin (D-26) ----

    private static string AppDir => Path.Combine(PackFixtures.RepoRoot(), "src", "DesktopPet.App");

    private static string StripComments(string text) =>
        string.Join('\n', text.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));

    [Fact]
    public void FrameCacheSource_HasNoLockInterlockedTaskOrThreadTokens()
    {
        var text = StripComments(File.ReadAllText(Path.Combine(PackFixtures.RepoRoot(), "src", "DesktopPet.Platform.Windows", "FrameCache.cs")));
        foreach (var token in new[] { @"\block\b", @"\bInterlocked\b", @"\bTask\b", @"\bThread\w*\b", @"\bvolatile\b" })
            Regex.IsMatch(text, token).ShouldBeFalse("FrameCache is UI-thread only; found token " + token);
    }

    private static readonly Regex MethodDecl = new(@"^    (?!//|\[|\{|\}|\s)[^=;]*?\b(\w+)\s*(<[^>]*>)?\s*\(", RegexOptions.Compiled);

    private static List<(string File, string Method)> PreloadCallSites()
    {
        var found = new List<(string, string)>();
        var files = Directory.GetFiles(AppDir, "PetController*.cs").Concat(Directory.GetFiles(AppDir, "PetInstance*.cs"));
        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (!lines[i].Contains(".Preload(") || lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                var method = "<unknown>";
                for (var j = i; j >= 0; j--)
                {
                    var m = MethodDecl.Match(lines[j]);
                    if (m.Success) { method = m.Groups[1].Value; break; }
                }
                found.Add((Path.GetFileName(file), method));
            }
        }
        return found;
    }

    [Fact]
    public void PreloadCallSites_AreNotInTickOrLoopCallbacks()
    {
        var sites = PreloadCallSites();
        var listing = string.Join(", ", sites.Select(s => s.File + "::" + s.Method));
        sites.Count.ShouldBeGreaterThanOrEqualTo(3, "Preload call sites found: " + listing);
        foreach (var (file, method) in sites)
        {
            method.ShouldNotBe("<unknown>", listing);
            new[] { "Tick", "TickHidden", "TickSystemPaused", "RunTick" }.ShouldNotContain(method, "Preload in loop callback; sites: " + listing);
        }
        // A lambda handed to LoopHost must not call Preload either.
        foreach (var file in Directory.GetFiles(AppDir, "Pet*.cs"))
            Regex.IsMatch(File.ReadAllText(file), @"new LoopHost\([^;]*Preload\(").ShouldBeFalse(file);
    }

    [Fact]
    public void LoopHost_MarshalsTicksOntoTheUiDispatcher()
    {
        var text = File.ReadAllText(Path.Combine(AppDir, "PetController.cs"));
        Regex.IsMatch(text, @"new LoopHost\(\s*Tick\s*,\s*\w+\s*=>\s*Dispatcher\.UIThread\.Post\(\s*\w+\s*\)\s*\)").ShouldBeTrue();
    }
}

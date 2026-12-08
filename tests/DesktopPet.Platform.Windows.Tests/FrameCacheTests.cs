using DesktopPet.Core.Packs;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class FrameCacheTests
{
    private static string Idle0 => Path.Combine(AppContext.BaseDirectory, "assets", "placeholder", "idle_0.png");

    [Fact]
    public void Load_ScaledTwice_Is128Square()
    {
        var f = FrameLoader.Load(Idle0, 2.0);
        f.Width.ShouldBe(128);
        f.Height.ShouldBe(128);
        f.Bgra.Length.ShouldBe(128 * 128 * 4);
    }

    [Fact]
    public void Load_TransparentBorderStaysZero()
    {
        var f = FrameLoader.Load(Idle0, 2.0);
        for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
                for (var c = 0; c < 4; c++)
                    f.Bgra[(y * f.Width + x) * 4 + c].ShouldBe((byte)0);
        for (var y = 0; y < f.Height; y++)
            for (var c = 0; c < 4; c++)
                f.Bgra[(y * f.Width + 0) * 4 + c].ShouldBe((byte)0);
    }

    [Fact]
    public void Load_BodyPixelIsPremultipliedBgra_AndAlphaIsBinary()
    {
        var f = FrameLoader.Load(Idle0, 2.0);
        var foundBody = false;
        for (var i = 0; i < f.Width * f.Height; i++)
        {
            var b = f.Bgra[i * 4]; var g = f.Bgra[i * 4 + 1]; var r = f.Bgra[i * 4 + 2]; var a = f.Bgra[i * 4 + 3];
            (a == 0 || a == 255).ShouldBeTrue();
            if (a == 0) { b.ShouldBe((byte)0); g.ShouldBe((byte)0); r.ShouldBe((byte)0); }
            if (b == 0x3D && g == 0x8A && r == 0xD9 && a == 0xFF) foundBody = true;
        }
        foundBody.ShouldBeTrue();
    }

    [Fact]
    public void Load_IsNearestNeighbor()
    {
        var f = FrameLoader.Load(Idle0, 2.0);
        int Px(int x, int y) => BitConverter.ToInt32(f.Bgra, (y * f.Width + x) * 4);
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                Px(2 * x, 2 * y).ShouldBe(Px(2 * x + 1, 2 * y + 1));
    }

    [Fact]
    public void Load_MissingFile_Throws()
    {
        Should.Throw<FileNotFoundException>(() => FrameLoader.Load(Path.Combine(AppContext.BaseDirectory, "nope.png"), 2.0));
    }

    private static string PackDir => Path.Combine(AppContext.BaseDirectory, "assets", "builtin-pack");

    private static LoadedPack PackAt(string dir, bool builtIn = true)
    {
        var result = PackValidator.Validate(dir);
        result.IsValid.ShouldBeTrue();
        return new LoadedPack(dir, "Calico", result.Manifest!, builtIn, result.FrameCounts);
    }

    private static FrameCache NewCache() => new(PackAt(PackDir));

    [Fact]
    public void Cache_Get_Idle0_At3_Is192_AndCached()
    {
        var c = NewCache();
        var a = c.Get("idle", 0, false, 3.0);
        a.Width.ShouldBe(192);
        a.Height.ShouldBe(192);
        c.Get("idle", 0, false, 3.0).ShouldBeSameAs(a);
    }

    [Fact]
    public void Cache_UnknownAnimation_FallsBackToIdle()
    {
        var c = NewCache();
        c.Get("sleep", 0, false, 2.0).ShouldBeSameAs(c.Get("idle", 0, false, 2.0));
        c.FrameCount("sleep").ShouldBe(c.FrameCount("idle"));
    }

    [Fact]
    public void Cache_IndexOutOfRange_Throws()
    {
        var c = NewCache();
        Should.Throw<ArgumentOutOfRangeException>(() => c.Get("idle", c.FrameCount("idle"), false, 2.0));
        Should.Throw<ArgumentOutOfRangeException>(() => c.Get("idle", -1, false, 2.0));
    }

    [Fact]
    public void Cache_Mirror_IsSeparateInstance_AndFlipped()
    {
        var c = NewCache();
        var a = c.Get("idle", 0, false, 2.0);
        var m = c.Get("idle", 0, true, 2.0);
        m.ShouldNotBeSameAs(a);
        for (var y = 0; y < a.Height; y++)
            for (var x = 0; x < a.Width; x++)
                BitConverter.ToInt32(m.Bgra, (y * m.Width + x) * 4)
                    .ShouldBe(BitConverter.ToInt32(a.Bgra, (y * a.Width + (a.Width - 1 - x)) * 4));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Cache_BadScale_Throws(double scale)
    {
        var c = NewCache();
        Should.Throw<ArgumentOutOfRangeException>(() => c.Get("idle", 0, false, scale));
    }

    [Fact]
    public void Cache_FifthScale_EvictsLeastRecentlyUsedScale()
    {
        var c = NewCache();
        var s1 = c.Get("idle", 0, false, 1.0);
        var s2 = c.Get("idle", 0, false, 2.0);
        for (var i = 3; i <= FrameCache.MaxScales; i++) c.Get("idle", 0, false, i);
        c.Get("idle", 0, false, 1.0).ShouldBeSameAs(s1); // touch 1.0, so 2.0 is now the oldest
        c.Get("idle", 0, false, FrameCache.MaxScales + 1);
        c.CachedScaleCount.ShouldBe(FrameCache.MaxScales);
        c.Get("idle", 0, false, 1.0).ShouldBeSameAs(s1);
        c.Get("idle", 0, false, 2.0).ShouldNotBeSameAs(s2); // evicted, rebuilt
    }

    [Fact]
    public void Cache_FrameCounts_MatchBuiltInPack()
    {
        var c = NewCache();
        c.FrameCount("idle").ShouldBe(17);
        c.FrameCount("walk").ShouldBe(6);
        c.FrameCount("held").ShouldBe(1);
    }

    [Fact]
    public void Cache_Preload_AndAllFramesLoad()
    {
        var c = NewCache();
        c.Preload(2.0);
        foreach (var name in PackLimits.RequiredAnimations)
            for (var i = 0; i < c.FrameCount(name); i++)
                c.Get(name, i, false, 2.0).Width.ShouldBe(128);
    }

    [Fact]
    public void Preload_CorruptStrip_Throws()
    {
        var dir = Path.Combine(Path.GetTempPath(), "pack_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var f in Directory.GetFiles(PackDir)) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
            var pack = PackAt(dir, false);
            var walk = File.ReadAllBytes(Path.Combine(PackDir, "walk.png"));
            File.WriteAllBytes(Path.Combine(dir, "walk.png"), walk.Take(60).Concat(Enumerable.Repeat((byte)0xAB, 40)).ToArray());
            Should.Throw<InvalidDataException>(() => new FrameCache(pack).Preload(2.0));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void OpaqueBounds_Scale2_IsTwiceScale1_AndInsideFrame()
    {
        var c = NewCache();
        var a = c.Get("idle", 0, false, 1.0).OpaqueBounds;
        var b = c.Get("idle", 0, false, 2.0).OpaqueBounds;
        b.ShouldBe(new DesktopPet.Core.PxRect(a.Left * 2, a.Top * 2, a.Right * 2, a.Bottom * 2));
        b.Left.ShouldBeGreaterThanOrEqualTo(0);
        b.Right.ShouldBeLessThanOrEqualTo(128);
        b.Bottom.ShouldBeLessThanOrEqualTo(128);
        (b.Right - b.Left).ShouldBeGreaterThan(0);
    }
}

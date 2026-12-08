using DesktopPet.Core.Packs;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class FrameLoaderStripTests
{
    private static string Pack => Path.Combine(AppContext.BaseDirectory, "assets", "builtin-pack");
    private static string Idle => Path.Combine(Pack, "idle.png");

    private static int Px(FrameBuffer f, int x, int y) => BitConverter.ToInt32(f.Bgra, (y * f.Width + x) * 4);

    [Fact]
    public void LoadStrip_Idle_Returns17Frames128Square()
    {
        var frames = FrameLoader.LoadStrip(Idle, 64, 64, 17, 2.0, false);
        frames.Length.ShouldBe(17);
        foreach (var f in frames) { f.Width.ShouldBe(128); f.Height.ShouldBe(128); }
    }

    [Fact]
    public void LoadStrip_Frame0_MatchesPlaceholderIdle0()
    {
        var strip = FrameLoader.LoadStrip(Idle, 64, 64, 17, 2.0, false)[0];
        var single = FrameLoader.Load(Path.Combine(AppContext.BaseDirectory, "assets", "placeholder", "idle_0.png"), 2.0);
        strip.Bgra.ShouldBe(single.Bgra);
    }

    [Fact]
    public void LoadStrip_Mirror_IsHorizontalFlip_AlphaBinary()
    {
        var a = FrameLoader.LoadStrip(Idle, 64, 64, 17, 2.0, false)[0];
        var m = FrameLoader.LoadStrip(Idle, 64, 64, 17, 2.0, true)[0];
        for (var y = 0; y < a.Height; y++)
            for (var x = 0; x < a.Width; x++)
            {
                Px(m, x, y).ShouldBe(Px(a, a.Width - 1 - x, y));
                var al = m.Bgra[(y * m.Width + x) * 4 + 3];
                (al == 0 || al == 255).ShouldBeTrue();
            }
    }

    [Fact]
    public void LoadStrip_IsNearestNeighbor()
    {
        var f = FrameLoader.LoadStrip(Idle, 64, 64, 17, 2.0, false)[3];
        for (var y = 0; y < 64; y++)
            for (var x = 0; x < 64; x++)
                Px(f, 2 * x, 2 * y).ShouldBe(Px(f, 2 * x + 1, 2 * y + 1));
    }

    [Fact]
    public void LoadStrip_MissingFile_Throws() =>
        Should.Throw<FileNotFoundException>(() => FrameLoader.LoadStrip(Path.Combine(Pack, "nope.png"), 64, 64, 1, 1, false));

    [Fact]
    public void LoadStrip_WrongFrameCountOrSize_Throws()
    {
        Should.Throw<InvalidDataException>(() => FrameLoader.LoadStrip(Idle, 64, 64, 16, 1, false));
        Should.Throw<InvalidDataException>(() => FrameLoader.LoadStrip(Idle, 64, 32, 17, 1, false));
        Should.Throw<InvalidDataException>(() => FrameLoader.LoadStrip(Idle, 60, 64, 17, 1, false));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void FlipHorizontal_IsByteIdenticalToLoadTimeMirror_IncludingBounds(double scale)
    {
        var plain = FrameLoader.LoadStrip(Idle, 64, 64, 17, scale, false);
        var mirrored = FrameLoader.LoadStrip(Idle, 64, 64, 17, scale, true);
        for (var i = 0; i < plain.Length; i++)
        {
            var flipped = FrameLoader.FlipHorizontal(plain[i]);
            flipped.ShouldNotBeSameAs(plain[i]);
            flipped.Width.ShouldBe(mirrored[i].Width);
            flipped.Bgra.ShouldBe(mirrored[i].Bgra);
            flipped.OpaqueBounds.ShouldBe(mirrored[i].OpaqueBounds);
        }
    }

    [Fact]
    public void FlipHorizontal_Twice_IsIdentity_AlphaBinary()
    {
        var f = FrameLoader.LoadStrip(Idle, 64, 64, 17, 2.0, false)[4];
        var back = FrameLoader.FlipHorizontal(FrameLoader.FlipHorizontal(f));
        back.Bgra.ShouldBe(f.Bgra);
        back.OpaqueBounds.ShouldBe(f.OpaqueBounds);
        for (var i = 3; i < back.Bgra.Length; i += 4) (back.Bgra[i] == 0 || back.Bgra[i] == 255).ShouldBeTrue();
    }

    [Fact]
    public void LoadStrip_Oversize_Throws()
    {
        var p = Path.Combine(Path.GetTempPath(), "big_" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            File.WriteAllBytes(p, new byte[PackLimits.MaxFileBytes + 1]);
            Should.Throw<InvalidDataException>(() => FrameLoader.LoadStrip(p, 64, 64, 1, 1, false));
        }
        finally { File.Delete(p); }
    }

    [Fact]
    public void LoadStrip_TruncatedPng_Throws()
    {
        var bytes = File.ReadAllBytes(Idle);
        var p = Path.Combine(Path.GetTempPath(), "trunc_" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            File.WriteAllBytes(p, bytes.Take(60).Concat(Enumerable.Repeat((byte)0xAB, 40)).ToArray());
            Should.Throw<InvalidDataException>(() => FrameLoader.LoadStrip(p, 64, 64, 17, 1, false));
        }
        finally { File.Delete(p); }
    }
}

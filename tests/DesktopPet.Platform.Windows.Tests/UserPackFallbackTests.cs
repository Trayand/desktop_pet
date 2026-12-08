using DesktopPet.Core.Packs;
using DesktopPet.Platform.Windows;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>MC-33/36: a user pack with swapped or damaged art must either load or be rejected cleanly, never take the app down.</summary>
public class UserPackFallbackTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "dp-userpack-" + Guid.NewGuid().ToString("N"));
    private static string Builtin => Path.Combine(AppContext.BaseDirectory, "assets", "builtin-pack");

    public UserPackFallbackTests() => Directory.CreateDirectory(_tmp);

    public void Dispose()
    {
        try { Directory.Delete(_tmp, true); } catch (IOException) { }
    }

    private string CopyPack(string name = "my pack")
    {
        var dir = Path.Combine(_tmp, name);
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(Builtin)) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
        return dir;
    }

    private static void Preload(LoadedPack p) => new FrameCache(p).Preload(2.0);

    private static void WritePng(string path, int w, int h, SKColorType ct)
    {
        var alpha = ct is SKColorType.Gray8 or SKColorType.Rgb565 ? SKAlphaType.Opaque : SKAlphaType.Premul;
        using var bmp = new SKBitmap(new SKImageInfo(w, h, ct, alpha));
        using (var c = new SKCanvas(bmp)) c.Clear(SKColors.Orange);
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
    }

    [Theory]
    [InlineData(SKColorType.Rgba8888)]
    [InlineData(SKColorType.Bgra8888)]
    [InlineData(SKColorType.Gray8)]
    [InlineData(SKColorType.Rgb565)]
    [InlineData(SKColorType.RgbaF16)]
    public void SwappedIdle_AnyPngFormat_LoadsAsUserPack(SKColorType ct)
    {
        var dir = CopyPack();
        WritePng(Path.Combine(dir, "idle.png"), 256, 64, ct);
        var r = PackLoader.Load(Builtin, dir);
        r.RejectedPackName.ShouldBeNull();
        r.Pack.ShouldNotBeNull();
        r.Pack!.IsBuiltIn.ShouldBeFalse();
        Should.NotThrow(() => Preload(r.Pack));
    }

    [Fact]
    public void WrongSizeIdle_IsRejected_BuiltinKept()
    {
        var dir = CopyPack();
        WritePng(Path.Combine(dir, "idle.png"), 100, 50, SKColorType.Rgba8888);
        var r = PackLoader.Load(Builtin, dir);
        r.Pack.ShouldNotBeNull();
        r.Pack!.IsBuiltIn.ShouldBeTrue();
        r.RejectedPackName.ShouldBe("my pack");
    }

    [Fact]
    public void TruncatedIdle_PassesValidator_ButPreloadThrows()
    {
        var dir = CopyPack();
        var p = Path.Combine(dir, "idle.png");
        File.WriteAllBytes(p, File.ReadAllBytes(p)[..200]);
        var r = PackLoader.Load(Builtin, dir);
        r.Pack.ShouldNotBeNull();
        r.Pack!.IsBuiltIn.ShouldBeFalse();
        Should.Throw<Exception>(() => Preload(r.Pack));
    }
}

/// <summary>Hand-built PNGs in every colour type and depth an image editor can export (MC-33: "swap the art").</summary>
public class UserPackPngVariantTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "dp-pngvar-" + Guid.NewGuid().ToString("N"));
    private static string Builtin => Path.Combine(AppContext.BaseDirectory, "assets", "builtin-pack");

    public UserPackPngVariantTests() => Directory.CreateDirectory(_tmp);

    public void Dispose()
    {
        try { Directory.Delete(_tmp, true); } catch (IOException) { }
    }

    private static uint Crc(byte[] d)
    {
        var c = 0xFFFFFFFFu;
        foreach (var b in d)
        {
            c ^= b;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        }
        return ~c;
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(len, (uint)data.Length);
        s.Write(len);
        var td = new byte[4 + data.Length];
        System.Text.Encoding.ASCII.GetBytes(type).CopyTo(td, 0);
        data.CopyTo(td, 4);
        s.Write(td);
        var crc = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(crc, Crc(td));
        s.Write(crc);
    }

    private static byte[] MakePng(int w, int h, byte colorType, byte depth)
    {
        var channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, _ => 4 };
        var bitsPerPixel = channels * depth;
        var rowBytes = (w * bitsPerPixel + 7) / 8;
        var raw = new byte[(rowBytes + 1) * h];
        for (var y = 0; y < h; y++)
            for (var i = 0; i < rowBytes; i++) raw[y * (rowBytes + 1) + 1 + i] = (byte)(37 * i + 11 * y);
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(0), (uint)w);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(4), (uint)h);
        ihdr[8] = depth; ihdr[9] = colorType;
        Chunk(ms, "IHDR", ihdr);
        if (colorType == 3)
        {
            var pal = new byte[3 * (1 << depth)];
            for (var i = 0; i < pal.Length; i++) pal[i] = (byte)(i * 7);
            Chunk(ms, "PLTE", pal);
        }
        using var z = new MemoryStream();
        using (var zs = new System.IO.Compression.ZLibStream(z, System.IO.Compression.CompressionLevel.Optimal, true)) zs.Write(raw);
        Chunk(ms, "IDAT", z.ToArray());
        Chunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    [Theory]
    [InlineData(0, 8)] [InlineData(0, 16)] [InlineData(0, 1)]
    [InlineData(2, 8)] [InlineData(2, 16)]
    [InlineData(3, 8)] [InlineData(3, 4)] [InlineData(3, 1)]
    [InlineData(4, 8)] [InlineData(4, 16)]
    [InlineData(6, 8)] [InlineData(6, 16)]
    public void SwappedIdle_EveryPngColourType_LoadsAndPreloads(byte colorType, byte depth)
    {
        var dir = Path.Combine(_tmp, "my pack");
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(Builtin)) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
        File.WriteAllBytes(Path.Combine(dir, "idle.png"), MakePng(256, 64, colorType, depth));

        var r = PackLoader.Load(Builtin, dir);
        r.RejectedPackName.ShouldBeNull();
        r.Pack!.IsBuiltIn.ShouldBeFalse();
        Should.NotThrow(() => new FrameCache(r.Pack).Preload(2.0));
    }
}

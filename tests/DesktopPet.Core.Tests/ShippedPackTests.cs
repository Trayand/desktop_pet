using Xunit;
using DesktopPet.Core.Packs;
using Shouldly;

namespace DesktopPet.Core.Tests;

public sealed class ShippedPackTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "dp-shipped-" + Guid.NewGuid().ToString("N"));

    internal static string BuiltIn => Path.Combine(AppContext.BaseDirectory, "assets", "builtin-pack");
    internal static string Example => Path.Combine(AppContext.BaseDirectory, "examples", "example-pack");

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    internal static void CopyDir(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(dst, Path.GetRelativePath(src, f));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(f, target, true);
        }
    }

    private static byte[] Png(int w, int h)
    {
        var b = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' };
        foreach (var v in new[] { w, h })
        {
            b.Add((byte)(v >> 24)); b.Add((byte)(v >> 16)); b.Add((byte)(v >> 8)); b.Add((byte)v);
        }
        b.AddRange(new byte[] { 8, 6, 0, 0, 0 });
        return b.ToArray();
    }

    [Fact]
    public void BuiltInPack_IsValid_WithExpectedFrameCounts()
    {
        var r = PackValidator.Validate(BuiltIn);
        r.Problems.ShouldBeEmpty();
        r.IsValid.ShouldBeTrue();
        r.Manifest!.FrameWidth.ShouldBe(64);
        r.Manifest.Animations.Keys.ShouldContain("idle");
        r.Manifest.Animations.Keys.ShouldContain("walk");
        r.Manifest.Animations.Keys.ShouldContain("held");
        r.FrameCounts["idle"].ShouldBe(17);
        r.FrameCounts["walk"].ShouldBe(6);
        r.FrameCounts["held"].ShouldBe(1);
    }

    [Fact]
    public void ExamplePack_IsValid_AndDeclaresOptionalAnimation()
    {
        var r = PackValidator.Validate(Example);
        r.Problems.ShouldBeEmpty();
        r.Manifest!.Animations.Keys.Any(k => !PackLimits.RequiredAnimations.Contains(k)).ShouldBeTrue();
    }

    [Fact]
    public void BuiltInPack_LoadsThroughLoader_AsBuiltIn()
    {
        var r = PackLoader.Load(BuiltIn, null);
        r.Pack.ShouldNotBeNull();
        r.Pack!.IsBuiltIn.ShouldBeTrue();
        r.RejectedPackName.ShouldBeNull();
    }

    [Fact]
    public void SwappedArt_WithSameManifest_StillValidates()
    {
        var copy = Path.Combine(_tmp, "recolour");
        CopyDir(BuiltIn, copy);
        var idle = Path.Combine(copy, "idle.png");
        var dims = PackValidator.Validate(BuiltIn);
        dims.IsValid.ShouldBeTrue();
        File.WriteAllBytes(idle, Png(17 * 64, 64));
        var r = PackValidator.Validate(copy);
        r.Problems.ShouldBeEmpty();
        r.FrameCounts["idle"].ShouldBe(17);
    }

    [Fact]
    public void WrongHeightIdle_IsRejected_NamingIdlePng()
    {
        var copy = Path.Combine(_tmp, "badheight");
        CopyDir(BuiltIn, copy);
        File.WriteAllBytes(Path.Combine(copy, "idle.png"), Png(17 * 64, 32));
        var r = PackValidator.Validate(copy);
        r.IsValid.ShouldBeFalse();
        r.Problems.Any(p => p.Path.Contains("idle.png") || p.Message.Contains("idle.png")).ShouldBeTrue();
    }
}

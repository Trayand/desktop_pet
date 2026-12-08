using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class SkinNamesTests
{
    [Theory]
    [InlineData("calico")]
    [InlineData("my-pack_2")]
    [InlineData("a")]
    [InlineData("abcdefghijklmnopqrstuvwxyz012345")]
    public void IsValid_Accepts(string name) => SkinNames.IsValid(name).ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    [InlineData("Calico")]
    [InlineData("has space")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("c:")]
    [InlineData("pack.zip")]
    [InlineData("café")]
    [InlineData("calico\n")]
    public void IsValid_Rejects(string? name) => SkinNames.IsValid(name).ShouldBeFalse();

    [Fact]
    public void TryResolve_Valid_ReturnsChildPath()
    {
        var root = Path.Combine(Path.GetTempPath(), "skins-root");
        SkinNames.TryResolve(root, "calico", out var p).ShouldBeTrue();
        p.ShouldBe(Path.GetFullPath(Path.Combine(root, "calico")));
    }

    [Fact]
    public void TryResolve_TrailingSeparator_Works()
    {
        var root = Path.Combine(Path.GetTempPath(), "skins-root") + Path.DirectorySeparatorChar;
        SkinNames.TryResolve(root, "calico", out var p).ShouldBeTrue();
        Path.GetFileName(p).ShouldBe("calico");
    }

    [Fact]
    public void TryResolve_Traversal_Rejected()
    {
        var root = Path.Combine(Path.GetTempPath(), "skins-root");
        SkinNames.TryResolve(root, "..", out var p).ShouldBeFalse();
        p.ShouldBe("");
        SkinNames.TryResolve(root, "..\\x", out _).ShouldBeFalse();
    }

    [Fact]
    public void TryResolve_DoesNotTouchDisk()
    {
        var root = Path.Combine(Path.GetTempPath(), "dpet-nonexistent-" + Guid.NewGuid().ToString("N"));
        SkinNames.TryResolve(root, "calico", out _).ShouldBeTrue();
        Directory.Exists(root).ShouldBeFalse();
    }
}

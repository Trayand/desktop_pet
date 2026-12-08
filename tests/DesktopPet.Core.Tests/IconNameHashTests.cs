using DesktopPet.Core.Shell;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class IconNameHashTests
{
    [Fact]
    public void Compute_IsCaseAndTrimInsensitive()
    {
        IconNameHash.Compute("Foo ").ShouldBe(IconNameHash.Compute("foo"));
    }

    [Fact]
    public void Compute_Is64LowercaseHex()
    {
        var h = IconNameHash.Compute("Recycle Bin");
        h.Length.ShouldBe(64);
        IconNameHash.IsValid(h).ShouldBeTrue();
        h.ShouldBe(h.ToLowerInvariant());
    }

    [Fact]
    public void Compute_NullAndEmpty_AreStableAndDoNotThrow()
    {
        var empty = IconNameHash.Compute("");
        empty.Length.ShouldBe(64);
        IconNameHash.Compute(null).ShouldBe(empty);
        // SHA-256 of the empty string.
        empty.ShouldBe("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855");
    }

    [Fact]
    public void IsValid_AcceptsOnlyExact64LowercaseHex()
    {
        var good = new string('a', 64);
        IconNameHash.IsValid(good).ShouldBeTrue();
        IconNameHash.IsValid(good.ToUpperInvariant()).ShouldBeFalse();
        IconNameHash.IsValid(new string('a', 63)).ShouldBeFalse();
        IconNameHash.IsValid(new string('a', 65)).ShouldBeFalse();
        IconNameHash.IsValid(new string('g', 64)).ShouldBeFalse();
        IconNameHash.IsValid(null).ShouldBeFalse();
    }

    [Fact]
    public void Create_TruncatesToMaxIcons()
    {
        var icons = Enumerable.Range(0, 401).Select(i => new IconSnapshot(IconNameHash.Compute("i" + i), i, i, true));
        var snap = DesktopSnapshot.Create(icons);
        snap.Icons.Count.ShouldBe(DesktopSnapshot.MaxIcons);
        DesktopSnapshot.MaxIcons.ShouldBe(400);
    }

    [Fact]
    public void ReaderAndWriter_AreSeparateContracts()
    {
        typeof(IDesktopShellReader).GetMethod("MoveIcon").ShouldBeNull();
        typeof(IDesktopIconWriter).GetMethod("ReadSnapshot").ShouldBeNull();
        typeof(IDesktopShellReader).IsAssignableFrom(typeof(IDesktopIconWriter)).ShouldBeFalse();
        typeof(IDesktopIconWriter).IsAssignableFrom(typeof(IDesktopShellReader)).ShouldBeFalse();
    }
}

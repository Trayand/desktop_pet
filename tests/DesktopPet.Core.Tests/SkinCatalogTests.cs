using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class SkinCatalogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-skins-" + Guid.NewGuid().ToString("N"));
    private string Root => Path.Combine(_dir, "skins");

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
        catch (UnauthorizedAccessException) { }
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

    private string WriteValid(string folder, string? name = null)
    {
        var d = Path.Combine(Root, folder);
        Directory.CreateDirectory(d);
        var nm = name is null ? "" : $"\"name\": \"{name}\", ";
        File.WriteAllText(Path.Combine(d, "pack.json"),
            "{ \"schemaVersion\": 1, \"frameWidth\": 64, \"frameHeight\": 64, " + nm +
            "\"animations\": { \"idle\": { \"file\": \"idle.png\", \"fps\": 8 }, \"walk\": { \"file\": \"walk.png\", \"fps\": 8 }, \"held\": { \"file\": \"held.png\", \"fps\": 8 } } }");
        File.WriteAllBytes(Path.Combine(d, "idle.png"), Png(128, 64));
        File.WriteAllBytes(Path.Combine(d, "walk.png"), Png(256, 64));
        File.WriteAllBytes(Path.Combine(d, "held.png"), Png(64, 64));
        return d;
    }

    private string WriteBroken(string folder)
    {
        var d = Path.Combine(Root, folder);
        Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(d, "pack.json"), "{ not json");
        return d;
    }

    [Fact]
    public void Enumerate_MissingRoot_EmptyAndNotCreated()
    {
        SkinCatalog.Enumerate(Root).ShouldBeEmpty();
        Directory.Exists(Root).ShouldBeFalse();
    }

    [Fact]
    public void Enumerate_ValidPack_UsesManifestName()
    {
        WriteValid("calico", "Calico Cat");
        var e = SkinCatalog.Enumerate(Root).ShouldHaveSingleItem();
        e.FolderName.ShouldBe("calico");
        e.IsValid.ShouldBeTrue();
        e.FirstProblem.ShouldBeNull();
        e.DisplayName.ShouldBe("Calico Cat");
    }

    [Fact]
    public void Enumerate_ValidPackWithoutName_UsesFolderName()
    {
        WriteValid("plain");
        SkinCatalog.Enumerate(Root).ShouldHaveSingleItem().DisplayName.ShouldBe("plain");
    }

    [Fact]
    public void Enumerate_BrokenManifest_ReportsFirstProblem()
    {
        var d = WriteBroken("bad");
        var expected = DesktopPet.Core.Packs.PackValidator.Validate(d).Problems[0].ToString();
        var e = SkinCatalog.Enumerate(Root).ShouldHaveSingleItem();
        e.IsValid.ShouldBeFalse();
        e.FirstProblem.ShouldBe(expected);
    }

    [Fact]
    public void Enumerate_SkipsUppercaseAndOrdersOrdinal()
    {
        WriteValid("zeta");
        WriteValid("alpha");
        WriteValid("Upper");
        SkinCatalog.Enumerate(Root).Select(x => x.FolderName).ShouldBe(new[] { "alpha", "zeta" });
    }

    [Fact]
    public void Enumerate_SkipsReparsePoint_SkippedIfOsRefuses()
    {
        var target = WriteValid("real");
        var link = Path.Combine(Root, "link");
        try { Directory.CreateSymbolicLink(link, target); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
        SkinCatalog.Enumerate(Root).Select(x => x.FolderName).ShouldBe(new[] { "real" });
    }

    [Fact]
    public void Startup_NullSaved_NothingNoNotice()
    {
        var r = SkinStartup.Resolve(null, Root, null);
        r.UserPackDir.ShouldBeNull();
        r.Notice.ShouldBeNull();
    }

    [Fact]
    public void Startup_ValidFolder_ReturnsPath()
    {
        var d = WriteValid("calico");
        var r = SkinStartup.Resolve("calico", Root, null);
        r.UserPackDir.ShouldBe(Path.GetFullPath(d));
        r.Notice.ShouldBeNull();
    }

    [Fact]
    public void Startup_InvalidName_NoticeWithoutEcho()
    {
        var r = SkinStartup.Resolve("..\\evil", Root, null);
        r.UserPackDir.ShouldBeNull();
        r.Notice.ShouldNotBeNull();
        r.Notice.ShouldNotContain("evil");
    }

    [Fact]
    public void Startup_MissingFolder_Notice()
    {
        var r = SkinStartup.Resolve("x", Root, null);
        r.UserPackDir.ShouldBeNull();
        r.Notice.ShouldBe("Skin 'x' was not found. Using the built-in pet.");
    }

    [Fact]
    public void Startup_InvalidPack_NoticeContainsProblem()
    {
        var d = WriteBroken("bad");
        var problem = DesktopPet.Core.Packs.PackValidator.Validate(d).Problems[0].ToString();
        var r = SkinStartup.Resolve("bad", Root, null);
        r.UserPackDir.ShouldBeNull();
        r.Notice.ShouldNotBeNull();
        r.Notice.ShouldContain(problem);
    }

    [Fact]
    public void Startup_EnvOverride_KeepsPrecedence()
    {
        WriteValid("calico");
        var r = SkinStartup.Resolve("calico", Root, "C:\\dev\\pack");
        r.UserPackDir.ShouldBeNull();
        r.Notice.ShouldBeNull();
    }
}

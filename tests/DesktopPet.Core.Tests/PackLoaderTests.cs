using Xunit;
using DesktopPet.Core.Packs;
using Shouldly;

namespace DesktopPet.Core.Tests;

public sealed class PackLoaderTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "dp-loader-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private string CopyBuiltIn(string name)
    {
        var dst = Path.Combine(_tmp, name);
        ShippedPackTests.CopyDir(ShippedPackTests.BuiltIn, dst);
        return dst;
    }

    private static string Builtin => ShippedPackTests.BuiltIn;

    [Fact]
    public void BlankUserDir_ReturnsBuiltIn()
    {
        foreach (var u in new string?[] { null, "", "   " })
        {
            var r = PackLoader.Load(Builtin, u);
            r.Pack.ShouldNotBeNull();
            r.Pack!.IsBuiltIn.ShouldBeTrue();
            r.RejectedPackName.ShouldBeNull();
            r.Problems.ShouldBeEmpty();
        }
    }

    [Fact]
    public void SameAsBuiltIn_ReturnsBuiltIn()
    {
        var r = PackLoader.Load(Builtin, Builtin.ToUpperInvariant() + Path.DirectorySeparatorChar);
        r.Pack!.IsBuiltIn.ShouldBeTrue();
        r.RejectedPackName.ShouldBeNull();
    }

    [Fact]
    public void ValidUserDir_ReturnsUserPack()
    {
        var user = CopyBuiltIn("mypack");
        var r = PackLoader.Load(Builtin, user);
        r.Pack.ShouldNotBeNull();
        r.Pack!.IsBuiltIn.ShouldBeFalse();
        r.Pack.Name.ShouldBe("Calico");
        r.RejectedPackName.ShouldBeNull();
        r.Pack.FrameCounts["idle"].ShouldBe(17);
    }

    [Fact]
    public void LongNameWithControlChars_IsSanitised()
    {
        var user = CopyBuiltIn("namepack");
        var p = Path.Combine(user, "pack.json");
        var json = File.ReadAllText(p).Replace("\"Calico\"", "\"Bad\\u0007Name" + new string('x', 80) + "\"");
        File.WriteAllText(p, json);
        var r = PackLoader.Load(Builtin, user);
        r.Pack!.IsBuiltIn.ShouldBeFalse();
        r.Pack.Name.Length.ShouldBe(40);
        r.Pack.Name.ShouldNotContain("\u0007");
    }

    [Fact]
    public void TraversalUserPack_FallsBackToBuiltIn()
    {
        var user = CopyBuiltIn("evil");
        var p = Path.Combine(user, "pack.json");
        File.WriteAllText(p, File.ReadAllText(p).Replace("\"idle.png\"", "\"../../evil.png\""));
        var r = PackLoader.Load(Builtin, user);
        r.Pack.ShouldNotBeNull();
        r.Pack!.IsBuiltIn.ShouldBeTrue();
        r.RejectedPackName.ShouldBe("evil");
        r.Problems.ShouldNotBeEmpty();
    }

    [Fact]
    public void MissingUserDir_FallsBackToBuiltIn()
    {
        var r = PackLoader.Load(Builtin, Path.Combine(_tmp, "nope"));
        r.Pack!.IsBuiltIn.ShouldBeTrue();
        r.RejectedPackName.ShouldBe("nope");
        r.Problems.ShouldNotBeEmpty();
        r.Problems[0].Message.ShouldContain("does not exist");
    }

    [Fact]
    public void NullAnimationEntryAndNulInPath_FallsBackWithoutThrowing()
    {
        var user = CopyBuiltIn("weird");
        File.WriteAllText(Path.Combine(user, "pack.json"),
            "{\"schemaVersion\":1,\"name\":\"W\",\"frameWidth\":64,\"frameHeight\":64,\"animations\":{\"idle\":null,\"walk\":{\"file\":\"wa\\u0000lk.png\",\"fps\":8},\"held\":{\"file\":\"held.png\",\"fps\":1}}}");
        var r = PackLoader.Load(Builtin, user);
        r.Pack!.IsBuiltIn.ShouldBeTrue();
        r.RejectedPackName.ShouldBe("weird");
        r.Problems.ShouldNotBeEmpty();
    }

    [Fact]
    public void BrokenBuiltIn_ReturnsNullPack_EvenWithValidUserPack()
    {
        var user = CopyBuiltIn("good");
        var broken = CopyBuiltIn("brokenbuiltin");
        File.Delete(Path.Combine(broken, "pack.json"));
        var r = PackLoader.Load(broken, user);
        r.Pack.ShouldBeNull();
        r.Problems.ShouldNotBeEmpty();
    }

    [Fact]
    public void Loader_DoesNotModifyPackFolders()
    {
        var user = CopyBuiltIn("readonlycheck");
        string Snapshot() => string.Join("|", Directory.GetFiles(user).OrderBy(f => f)
            .Select(f => Path.GetFileName(f) + ":" + new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks));
        var before = Snapshot();
        PackLoader.Load(Builtin, user);
        Snapshot().ShouldBe(before);
    }
}

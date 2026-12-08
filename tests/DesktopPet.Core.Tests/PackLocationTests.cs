using Xunit;
using DesktopPet.Core.Packs;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class PackLocationTests
{
    [Fact]
    public void Env_var_name_is_fixed() => PackLocation.EnvVar.ShouldBe("DESKTOPPET_PACK_DIR");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_override_returns_builtin(string? value) =>
        PackLocation.Resolve(value, @"C:\app\packs").ShouldBe(@"C:\app\packs");

    [Fact]
    public void Override_wins() =>
        PackLocation.Resolve(@"C:\dev\pack", @"C:\app\packs").ShouldBe(@"C:\dev\pack");
}

using Xunit;
using DesktopPet.Core.Persistence;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class AppPathsTests
{
    [Fact]
    public void Override_is_used_when_set()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dpet-override");
        AppPaths.Resolve(dir).ShouldBe(dir);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_override_falls_back_to_appdata(string? value)
    {
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopPet");
        AppPaths.Resolve(value).ShouldBe(expected);
    }
}

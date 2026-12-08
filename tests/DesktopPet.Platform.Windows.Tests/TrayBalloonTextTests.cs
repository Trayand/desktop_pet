using DesktopPet.Platform.Windows;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class TrayBalloonTextTests
{
    [Fact]
    public void Limits_match_shell_buffers()
    {
        Assert.Equal(63, TrayBalloonText.TitleMax);
        Assert.Equal(255, TrayBalloonText.TextMax);
    }

    [Fact]
    public void Short_text_is_unchanged() => Assert.Equal("short", TrayBalloonText.Clamp("short", 63));

    [Fact]
    public void Long_text_never_exceeds_limit()
    {
        var r = TrayBalloonText.Clamp(new string('a', 100), 63);
        Assert.True(r.Length <= 63);
        Assert.EndsWith("…", r);
    }

    [Fact]
    public void Exactly_at_limit_is_unchanged()
    {
        var s = new string('b', 63);
        Assert.Equal(s, TrayBalloonText.Clamp(s, 63));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Null_or_empty_gives_empty(string? input) => Assert.Equal("", TrayBalloonText.Clamp(input, 63));

    [Fact]
    public void Control_characters_become_spaces()
    {
        Assert.Equal("a b c d e", TrayBalloonText.Clamp("a\rb\nc\td\0e", 63));
    }
}

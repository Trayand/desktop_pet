using DesktopPet.Core;
using Xunit;

namespace DesktopPet.Core.Tests;

public class ScalePolicyUserTests
{
    [Theory]
    [InlineData(96, 100, 1.0)] [InlineData(96, 150, 1.5)] [InlineData(96, 200, 2.0)]
    [InlineData(144, 100, 1.5)] [InlineData(144, 150, 2.0)] [InlineData(120, 200, 2.5)]
    public void Effective(int dpi, int pct, double expected) => Assert.Equal(expected, ScalePolicy.EffectiveScale(dpi, pct), 9);

    [Theory] [InlineData(96, 150, 96)] [InlineData(144, 150, 128)] [InlineData(120, 200, 160)]
    public void Window(int dpi, int pct, int expected) => Assert.Equal(expected, ScalePolicy.WindowSize(dpi, pct));

    [Fact] public void Old_overloads_unchanged()
    {
        Assert.Equal(1.0, ScalePolicy.EffectiveScale(96)); Assert.Equal(1.5, ScalePolicy.EffectiveScale(144)); Assert.Equal(64, ScalePolicy.WindowSize(96));
    }

    [Theory]
    [InlineData(100, 100)] [InlineData(150, 150)] [InlineData(200, 200)] [InlineData(120, 100)] [InlineData(175, 150)]
    [InlineData(999, 200)] [InlineData(0, 100)] [InlineData(-5, 100)] [InlineData(130, 150)]
    public void Normalize(int input, int expected) => Assert.Equal(expected, ScalePolicy.NormalizeUserPercent(input));

    [Fact] public void Presets() => Assert.Equal(new[] { 100, 150, 200 }, ScalePolicy.UserPercents);
}

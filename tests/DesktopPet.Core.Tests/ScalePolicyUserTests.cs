using DesktopPet.Core;
using DesktopPet.Core.Persistence;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// User pet size (owner direction 2026-12-11): 50% to 150% in steps of 10, default 100. The DPI factor is snapped
/// (see ScalePolicyTests) and the user percent then multiplies it exactly, so every step changes the size.
/// </summary>
public class ScalePolicyUserTests
{
    [Theory]
    [InlineData(96, 100, 1.0)] [InlineData(96, 150, 1.5)] [InlineData(96, 50, 0.5)] [InlineData(96, 80, 0.8)]
    [InlineData(96, 120, 1.2)] [InlineData(144, 100, 1.5)] [InlineData(144, 150, 2.25)] [InlineData(144, 50, 0.75)]
    [InlineData(120, 150, 1.5)] [InlineData(120, 50, 0.5)] [InlineData(192, 50, 1.0)] [InlineData(192, 150, 3.0)]
    public void Effective(int dpi, int pct, double expected) => Assert.Equal(expected, ScalePolicy.EffectiveScale(dpi, pct), 9);

    [Theory]
    [InlineData(96, 150, 96)] [InlineData(96, 50, 32)] [InlineData(96, 60, 38)] [InlineData(96, 90, 58)]
    [InlineData(144, 150, 144)] [InlineData(120, 150, 96)] [InlineData(192, 50, 64)]
    public void Window(int dpi, int pct, int expected) => Assert.Equal(expected, ScalePolicy.WindowSize(dpi, pct));

    [Fact] public void Old_overloads_unchanged()
    {
        Assert.Equal(1.0, ScalePolicy.EffectiveScale(96)); Assert.Equal(1.5, ScalePolicy.EffectiveScale(144)); Assert.Equal(64, ScalePolicy.WindowSize(96));
    }

    [Fact]
    public void Every_step_gives_a_distinct_size_of_at_least_32_px_at_96_dpi()
    {
        var sizes = ScalePolicy.UserPercents.Select(p => ScalePolicy.WindowSize(96, p)).ToArray();
        Assert.Equal(sizes.Length, sizes.Distinct().Count());
        Assert.True(sizes.Min() >= 32);
        Assert.Equal(sizes.OrderBy(x => x).ToArray(), sizes);
    }

    [Theory]
    [InlineData(100, 100)] [InlineData(150, 150)] [InlineData(50, 50)] [InlineData(80, 80)] [InlineData(120, 120)]
    [InlineData(200, 150)] [InlineData(999, 150)] [InlineData(45, 50)] [InlineData(1, 50)] [InlineData(0, 100)]
    [InlineData(-5, 100)] [InlineData(84, 80)] [InlineData(86, 90)] [InlineData(175, 150)]
    public void Normalize(int input, int expected) => Assert.Equal(expected, ScalePolicy.NormalizeUserPercent(input));

    // Ties go to the smaller size.
    [Theory] [InlineData(85, 80)] [InlineData(55, 50)] [InlineData(145, 140)]
    public void Normalize_ties_go_down(int input, int expected) => Assert.Equal(expected, ScalePolicy.NormalizeUserPercent(input));

    [Fact] public void Presets() =>
        Assert.Equal(new[] { 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150 }, ScalePolicy.UserPercents);

    [Fact] public void Default_is_100() => Assert.Equal(100, AppSettingsFile.Defaults.PetScale);
}

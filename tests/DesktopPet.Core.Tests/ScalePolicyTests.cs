using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ScalePolicyTests
{
    [Theory]
    [InlineData(96, 1.0, 64)]
    [InlineData(120, 1.0, 64)]   // 1.25 snaps to 1
    [InlineData(144, 1.5, 96)]   // 0.5 from an integer: stays
    [InlineData(168, 2.0, 128)]  // 1.75 snaps to 2
    [InlineData(192, 2.0, 128)]
    [InlineData(240, 2.5, 160)]
    public void Standard_dpi_values(int dpi, double scale, int size)
    {
        ScalePolicy.EffectiveScale(dpi).ShouldBe(scale, 1e-9);
        ScalePolicy.WindowSize(dpi).ShouldBe(size);
    }

    [Fact]
    public void Raw_2_2_snaps_to_2()
    {
        // 2.2 = dpi/96 -> dpi = 211.2
        ScalePolicy.EffectiveScale(211.2).ShouldBe(2.0, 1e-9);
    }

    [Fact]
    public void Raw_2_3_stays()
    {
        ScalePolicy.EffectiveScale(220.8).ShouldBe(2.3, 1e-9);
    }
}

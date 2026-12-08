using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

[Collection("BatteryProbe")]
public class BatteryProbeTests
{
    [Fact]
    public void Override_values_map_unchanged()
    {
        try
        {
            BatteryProbe.ReaderOverride = () => (true, 1, 8, 77);
            BatteryProbe.TryRead(out var ac, out var flag, out var pct).ShouldBeTrue();
            ac.ShouldBe((byte)1);
            flag.ShouldBe((byte)8);
            pct.ShouldBe((byte)77);
        }
        finally { BatteryProbe.ReaderOverride = null; }
    }

    [Fact]
    public void Override_offline_low_battery_maps_unchanged()
    {
        try
        {
            BatteryProbe.ReaderOverride = () => (true, 0, 4, 12);
            BatteryProbe.TryRead(out var ac, out var flag, out var pct).ShouldBeTrue();
            ac.ShouldBe((byte)0);
            flag.ShouldBe((byte)4);
            pct.ShouldBe((byte)12);
        }
        finally { BatteryProbe.ReaderOverride = null; }
    }

    [Fact]
    public void Failure_returns_false_with_zeroed_outputs()
    {
        try
        {
            BatteryProbe.ReaderOverride = () => (false, 9, 9, 9);
            BatteryProbe.TryRead(out var ac, out var flag, out var pct).ShouldBeFalse();
            ac.ShouldBe((byte)0);
            flag.ShouldBe((byte)0);
            pct.ShouldBe((byte)0);
        }
        finally { BatteryProbe.ReaderOverride = null; }
    }

    [Fact]
    public void Native_failure_exception_returns_false_and_does_not_throw()
    {
        try
        {
            BatteryProbe.ReaderOverride = () => throw new EntryPointNotFoundException();
            bool ok = true;
            byte ac = 1, flag = 1, pct = 1;
            Should.NotThrow(() => ok = BatteryProbe.TryRead(out ac, out flag, out pct));
            ok.ShouldBeFalse();
            ac.ShouldBe((byte)0);
            flag.ShouldBe((byte)0);
            pct.ShouldBe((byte)0);
        }
        finally { BatteryProbe.ReaderOverride = null; }
    }

    [Fact]
    public void Live_read_does_not_throw_and_values_are_in_documented_ranges()
    {
        BatteryProbe.ReaderOverride = null;
        bool ok = false;
        byte ac = 0, flag = 0, pct = 0;
        Should.NotThrow(() => ok = BatteryProbe.TryRead(out ac, out flag, out pct));
        if (ok)
        {
            new byte[] { 0, 1, 255 }.ShouldContain(ac);
            (pct <= 100 || pct == 255).ShouldBeTrue();
        }
    }
}

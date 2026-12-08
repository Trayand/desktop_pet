using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class BatteryPolicyTests
{
    private static BatteryReading Off(byte percent, byte flag = 0) => new(0, flag, percent);
    private static BatteryReading On(byte percent) => new(1, 8, percent);

    [Fact]
    public void Constants_match_the_decision()
    {
        BatteryPolicy.TriggerPercent.ShouldBe(20);
        BatteryPolicy.RearmPercent.ShouldBe(35);
    }

    [Fact]
    public void Offline_at_twenty_fires_once_and_not_again_while_falling()
    {
        var p = new BatteryPolicy();
        p.Poll(Off(20)).ShouldBeTrue();
        p.Poll(Off(19)).ShouldBeFalse();
        p.Poll(Off(18)).ShouldBeFalse();
        p.Poll(Off(5)).ShouldBeFalse();
    }

    [Fact]
    public void Offline_at_twenty_one_never_fires()
    {
        new BatteryPolicy().Poll(Off(21)).ShouldBeFalse();
    }

    [Fact]
    public void Between_twenty_one_and_thirty_four_nothing_changes()
    {
        var p = new BatteryPolicy();
        p.Poll(Off(20)).ShouldBeTrue();
        for (byte pct = 21; pct <= 34; pct++) p.Poll(Off(pct)).ShouldBeFalse();
        p.Poll(Off(20)).ShouldBeFalse();
    }

    [Fact]
    public void Rearms_at_thirty_five_and_fires_again_at_twenty()
    {
        var p = new BatteryPolicy();
        p.Poll(Off(20)).ShouldBeTrue();
        p.Poll(Off(35)).ShouldBeFalse();
        p.Poll(Off(20)).ShouldBeTrue();
    }

    [Fact]
    public void Ac_online_rearms_without_firing()
    {
        var p = new BatteryPolicy();
        p.Poll(Off(20)).ShouldBeTrue();
        p.Poll(On(10)).ShouldBeFalse();
        p.Poll(Off(10)).ShouldBeTrue();
    }

    [Fact]
    public void Fresh_policy_starts_armed()
    {
        new BatteryPolicy().Poll(Off(15)).ShouldBeTrue();
    }

    [Theory]
    [InlineData((byte)128, (byte)10)]
    [InlineData((byte)128, (byte)50)]
    [InlineData((byte)255, (byte)10)]
    public void No_battery_or_unknown_flag_never_fires(byte flag, byte percent)
    {
        new BatteryPolicy().Poll(new BatteryReading(0, flag, percent)).ShouldBeFalse();
    }

    [Theory]
    [InlineData((byte)255)]
    [InlineData((byte)101)]
    [InlineData((byte)200)]
    public void Percent_above_hundred_is_ignored(byte percent)
    {
        new BatteryPolicy().Poll(Off(percent)).ShouldBeFalse();
    }

    [Fact]
    public void Ac_line_status_unknown_is_ignored()
    {
        new BatteryPolicy().Poll(new BatteryReading(255, 0, 10)).ShouldBeFalse();
    }

    [Fact]
    public void Ignored_readings_leave_armed_state_unchanged()
    {
        var p = new BatteryPolicy();
        p.Poll(new BatteryReading(0, 128, 10)).ShouldBeFalse();
        p.Poll(new BatteryReading(0, 255, 255)).ShouldBeFalse();
        p.Poll(new BatteryReading(255, 0, 10)).ShouldBeFalse();
        p.Poll(Off(10)).ShouldBeTrue();
    }

    [Fact]
    public void Ignored_readings_do_not_rearm_a_fired_state()
    {
        var p = new BatteryPolicy();
        p.Poll(Off(10)).ShouldBeTrue();
        p.Poll(new BatteryReading(255, 255, 255)).ShouldBeFalse();
        p.Poll(new BatteryReading(0, 128, 90)).ShouldBeFalse();
        p.Poll(new BatteryReading(0, 0, 255)).ShouldBeFalse();
        p.Poll(Off(10)).ShouldBeFalse();
    }

    [Fact]
    public void Percent_zero_with_valid_flag_fires()
    {
        new BatteryPolicy().Poll(Off(0)).ShouldBeTrue();
    }

    [Fact]
    public void Charging_flag_bit_does_not_hide_a_valid_reading_when_offline()
    {
        // flag 4 = critical, 2 = low: both are valid battery readings
        new BatteryPolicy().Poll(Off(10, 4)).ShouldBeTrue();
    }
}

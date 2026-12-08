using DesktopPet.Core.Packs;
using DesktopPet.Core.Packs.Shimeji;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Pose durations become a single-fps strip within the slot and fps limits (D-11).</summary>
public class ShimejiDurationsTests
{
    private static int[] Repeat(int value, int count) => Enumerable.Repeat(value, count).ToArray();

    [Fact]
    public void Common_divisor_gives_exact_timing_with_repeated_slots()
    {
        var plan = ShimejiFramePlanner.Plan(new[] { 4, 4, 8 }, 40, false);
        plan.PoseIndexPerSlot.ShouldBe(new[] { 0, 1, 2, 2 });
        plan.Fps.ShouldBe(6.25);
        plan.TimingApproximated.ShouldBeFalse();
        plan.DroppedPoses.ShouldBe(0);
    }

    [Fact]
    public void One_tick_poses_play_at_the_tick_rate()
    {
        var plan = ShimejiFramePlanner.Plan(new[] { 1, 1 }, 40, false);
        plan.PoseIndexPerSlot.ShouldBe(new[] { 0, 1 });
        plan.Fps.ShouldBe(25);
        plan.TimingApproximated.ShouldBeFalse();
    }

    [Fact]
    public void Rest_class_is_capped_at_twelve_fps()
    {
        var plan = ShimejiFramePlanner.Plan(new[] { 1, 1 }, 40, true);
        plan.PoseIndexPerSlot.ShouldBe(new[] { 0, 1 });
        plan.Fps.ShouldBe(1000.0 / 120);
        plan.Fps.ShouldBeLessThanOrEqualTo(PackLimits.MaxRestFps);
        plan.TimingApproximated.ShouldBeTrue();
    }

    [Fact]
    public void Fast_ticks_are_capped_at_sixty_fps()
    {
        var plan = ShimejiFramePlanner.Plan(new[] { 1, 1 }, 5, false);
        plan.Fps.ShouldBeLessThanOrEqualTo(PackLimits.MaxFps);
        plan.PoseIndexPerSlot.ShouldBe(new[] { 0, 1 });
        plan.TimingApproximated.ShouldBeTrue();
    }

    [Fact]
    public void Base_tick_is_coarsened_before_any_pose_is_dropped()
    {
        var plan = ShimejiFramePlanner.Plan(new[] { 100, 1 }, 40, false);
        plan.PoseIndexPerSlot.Count.ShouldBeLessThanOrEqualTo(PackLimits.MaxFramesPerAnimation);
        plan.PoseIndexPerSlot.Count.ShouldBe(26); // base 4 is the first that fits: 25 + 1
        plan.PoseIndexPerSlot.Distinct().ShouldBe(new[] { 0, 1 });
        plan.Fps.ShouldBe(6.25);
        plan.DroppedPoses.ShouldBe(0);
        plan.TimingApproximated.ShouldBeTrue();
    }

    [Fact]
    public void More_poses_than_slots_are_sampled_over_total_time()
    {
        var plan = ShimejiFramePlanner.Plan(Repeat(1, 40), 40, false);
        plan.PoseIndexPerSlot.Count.ShouldBe(32);
        plan.PoseIndexPerSlot.Distinct().Count().ShouldBe(32);
        plan.PoseIndexPerSlot.ShouldBe(plan.PoseIndexPerSlot.OrderBy(i => i));
        plan.DroppedPoses.ShouldBe(8);
        plan.TimingApproximated.ShouldBeTrue();
    }

    [Fact]
    public void Sampled_strip_keeps_the_length_of_the_cycle()
    {
        var plan = ShimejiFramePlanner.Plan(Repeat(1, 40), 40, false);
        plan.Fps.ShouldBe(20); // 32 slots over 40 ticks of 40 ms
        var uneven = ShimejiFramePlanner.Plan(Repeat(1, 32).Append(10000).ToArray(), 40, false);
        (uneven.PoseIndexPerSlot.Count / uneven.Fps).ShouldBe(10032 * 0.040, 0.001);
    }

    [Theory]
    [InlineData(false, 60)]
    [InlineData(true, 12)]
    public void Sampled_strip_never_exceeds_the_fps_cap(bool rest, int cap)
    {
        var plan = ShimejiFramePlanner.Plan(Repeat(1, 40), 1, rest);
        plan.PoseIndexPerSlot.Count.ShouldBe(32);
        plan.Fps.ShouldBeLessThanOrEqualTo(cap);
        plan.Fps.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Huge_durations_and_pose_counts_stay_bounded()
    {
        var plan = ShimejiFramePlanner.Plan(Repeat(int.MaxValue, 20000), 1000, false);
        plan.PoseIndexPerSlot.Count.ShouldBe(32);
        plan.Fps.ShouldBeGreaterThan(0);
        plan.DroppedPoses.ShouldBe(20000 - 32);

        var two = ShimejiFramePlanner.Plan(new[] { int.MaxValue, 1 }, 40, false);
        two.PoseIndexPerSlot.Count.ShouldBeLessThanOrEqualTo(32);
        two.PoseIndexPerSlot.Distinct().ShouldBe(new[] { 0, 1 });
        two.TimingApproximated.ShouldBeTrue();
    }

    [Fact]
    public void Empty_list_is_an_argument_error()
        => Should.Throw<ArgumentException>(() => ShimejiFramePlanner.Plan(Array.Empty<int>(), 40, false));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1001)]
    public void Tick_outside_the_range_is_an_argument_error(int tickMs)
        => Should.Throw<ArgumentException>(() => ShimejiFramePlanner.Plan(new[] { 1 }, tickMs, false));

    [Fact]
    public void Duration_below_one_is_an_argument_error()
        => Should.Throw<ArgumentException>(() => ShimejiFramePlanner.Plan(new[] { 1, 0 }, 40, false));
}

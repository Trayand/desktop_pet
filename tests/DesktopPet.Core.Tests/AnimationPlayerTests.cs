using Xunit;
using DesktopPet.Core.Packs;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class AnimationPlayerTests
{
    private static TimeSpan Ms(double v) => TimeSpan.FromMilliseconds(v);

    [Fact]
    public void Ten_fps_wraps_after_four_frames()
    {
        var f0 = AnimationPlayer.FrameAt(Ms(0), 4, 10, true);
        f0.Index.ShouldBe(0);
        f0.UntilNext.ShouldBe(Ms(100));
        AnimationPlayer.FrameAt(Ms(100), 4, 10, true).Index.ShouldBe(1);
        var f3 = AnimationPlayer.FrameAt(Ms(399), 4, 10, true);
        f3.Index.ShouldBe(3);
        f3.UntilNext.ShouldBe(Ms(1));
        AnimationPlayer.FrameAt(Ms(400), 4, 10, true).Index.ShouldBe(0);
    }

    [Fact]
    public void Twelve_fps_does_not_drift()
    {
        AnimationPlayer.FrameAt(Ms(83.4), 100, 12, true).Index.ShouldBe(1);
        // 60 s * 12 fps = 720 steps exactly -> 720 % 10 = 0
        AnimationPlayer.FrameAt(TimeSpan.FromSeconds(60), 10, 12, true).Index.ShouldBe(0);
        AnimationPlayer.FrameAt(TimeSpan.FromSeconds(60) + Ms(84), 10, 12, true).Index.ShouldBe(1);
    }

    [Fact]
    public void Non_looping_holds_last_frame_and_finishes()
    {
        var mid = AnimationPlayer.FrameAt(Ms(100), 3, 10, false);
        mid.Index.ShouldBe(1);
        mid.Finished.ShouldBeFalse();

        var done = AnimationPlayer.FrameAt(Ms(300), 3, 10, false);
        done.Index.ShouldBe(2);
        done.Finished.ShouldBeTrue();
        done.UntilNext.ShouldBe(TimeSpan.Zero);

        AnimationPlayer.FrameAt(TimeSpan.FromHours(1), 3, 10, false).Index.ShouldBe(2);
    }

    [Fact]
    public void Single_frame_is_always_index_zero()
    {
        var once = AnimationPlayer.FrameAt(Ms(5000), 1, 10, false);
        once.Index.ShouldBe(0);
        once.Finished.ShouldBeTrue();

        var looped = AnimationPlayer.FrameAt(Ms(5000), 1, 10, true);
        looped.Index.ShouldBe(0);
        looped.Finished.ShouldBeFalse();
        looped.UntilNext.ShouldBeGreaterThan(TimeSpan.Zero);
    }

    [Fact]
    public void Negative_elapsed_clamps_to_zero()
    {
        var f = AnimationPlayer.FrameAt(Ms(-50), 4, 10, true);
        f.Index.ShouldBe(0);
        f.UntilNext.ShouldBe(Ms(100));
    }

    [Fact]
    public void Zero_fps_or_frames_is_defensive()
    {
        var a = AnimationPlayer.FrameAt(Ms(100), 4, 0, true);
        a.Index.ShouldBe(0);
        a.Finished.ShouldBeTrue();
        var b = AnimationPlayer.FrameAt(Ms(100), 0, 10, true);
        b.Index.ShouldBe(0);
        b.Finished.ShouldBeTrue();
    }

    [Fact]
    public void Until_next_is_never_zero_while_running()
    {
        AnimationPlayer.FrameAt(Ms(99.99999), 4, 10, true).UntilNext.Ticks.ShouldBeGreaterThanOrEqualTo(1);
    }
}

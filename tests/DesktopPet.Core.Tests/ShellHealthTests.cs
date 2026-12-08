using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class ShellHealthTests
{
    private static ShellReadResult Fail(ShellFailure f) => new(f, null);
    private static ShellReadResult Good(bool hidden = false) =>
        new(ShellFailure.None, DesktopSnapshot.Create(Array.Empty<IconSnapshot>(), iconsHidden: hidden));

    private static (ShellHealth h, FakePrankClock c) Make()
    {
        var c = new FakePrankClock();
        return (new ShellHealth(c), c);
    }

    [Fact]
    public void Starts_healthy_and_can_attempt()
    {
        var (h, _) = Make();
        h.State.ShouldBe(ShellHealthState.Healthy);
        h.CanAttempt().ShouldBeTrue();
        h.ReasonCode.ShouldBeNull();
    }

    [Fact]
    public void Ok_result_is_healthy_and_copies_hidden()
    {
        var (h, _) = Make();
        h.Report(Good(hidden: true));
        h.State.ShouldBe(ShellHealthState.Healthy);
        h.IconsHidden.ShouldBeTrue();
        h.Report(Good(hidden: false));
        h.IconsHidden.ShouldBeFalse();
    }

    [Fact]
    public void NotReady_backoff_follows_exact_schedule()
    {
        var (h, c) = Make();
        var expected = new[] { 2, 4, 8, 16, 32, 60, 60 };
        double total = 0;
        for (var i = 0; i < expected.Length; i++)
        {
            h.Report(Fail(ShellFailure.NotReady));
            h.State.ShouldBe(ShellHealthState.NotReady);
            h.UntilNextAttempt()!.Value.TotalSeconds.ShouldBe(expected[i]);
            h.CanAttempt().ShouldBeFalse();
            c.Advance(TimeSpan.FromSeconds(expected[i]));
            total += expected[i];
            h.CanAttempt().ShouldBeTrue();
            if (i == 4) total.ShouldBe(62);
        }
    }

    [Fact]
    public void NotReady_wait_not_elapsed_blocks_until_exact_moment()
    {
        var (h, c) = Make();
        h.Report(Fail(ShellFailure.NotReady));
        c.Advance(TimeSpan.FromSeconds(1.9));
        h.CanAttempt().ShouldBeFalse();
        c.Advance(TimeSpan.FromSeconds(0.1));
        h.CanAttempt().ShouldBeTrue();
    }

    [Fact]
    public void Success_resets_backoff()
    {
        var (h, _) = Make();
        h.Report(Fail(ShellFailure.NotReady));
        h.Report(Fail(ShellFailure.NotReady));
        h.Report(Good());
        h.Report(Fail(ShellFailure.NotReady));
        h.UntilNextAttempt()!.Value.TotalSeconds.ShouldBe(2);
    }

    [Fact]
    public void DeadObject_is_not_ready_and_invalidates_exactly_once()
    {
        var (h, _) = Make();
        h.Report(Fail(ShellFailure.DeadObject));
        h.State.ShouldBe(ShellHealthState.NotReady);
        h.NeedsInvalidate.ShouldBeTrue();
        h.NeedsInvalidate.ShouldBeFalse();
    }

    [Fact]
    public void Failure_after_dead_object_is_generic_not_ready()
    {
        var (h, c) = Make();
        h.Report(Fail(ShellFailure.DeadObject));
        c.Advance(TimeSpan.FromSeconds(2));
        h.Report(Fail(ShellFailure.NotReady));
        h.State.ShouldBe(ShellHealthState.NotReady);
        h.NeedsInvalidate.ShouldBeTrue();
        h.NeedsInvalidate.ShouldBeFalse();
        h.UntilNextAttempt()!.Value.TotalSeconds.ShouldBe(4);
    }

    [Fact]
    public void Three_timeouts_cool_down_for_sixty_seconds()
    {
        var (h, c) = Make();
        h.Report(Fail(ShellFailure.Timeout));
        h.Report(Fail(ShellFailure.Timeout));
        h.State.ShouldNotBe(ShellHealthState.CoolingDown);
        h.Report(Fail(ShellFailure.Timeout));
        h.State.ShouldBe(ShellHealthState.CoolingDown);
        h.ReasonCode.ShouldBe("shell-timeout");
        h.CanAttempt().ShouldBeFalse();
        c.Advance(TimeSpan.FromSeconds(59));
        h.CanAttempt().ShouldBeFalse();
        c.Advance(TimeSpan.FromSeconds(1));
        h.CanAttempt().ShouldBeTrue();
    }

    [Fact]
    public void Success_between_timeouts_resets_count()
    {
        var (h, _) = Make();
        h.Report(Fail(ShellFailure.Timeout));
        h.Report(Fail(ShellFailure.Timeout));
        h.Report(Good());
        h.Report(Fail(ShellFailure.Timeout));
        h.Report(Fail(ShellFailure.Timeout));
        h.State.ShouldNotBe(ShellHealthState.CoolingDown);
    }

    [Fact]
    public void Unsupported_disables_until_restart()
    {
        var (h, c) = Make();
        h.Report(Fail(ShellFailure.Unsupported));
        h.State.ShouldBe(ShellHealthState.DisabledUntilRestart);
        h.ReasonCode.ShouldBe("shell-unsupported");
        c.Advance(TimeSpan.FromDays(1));
        h.CanAttempt().ShouldBeFalse();
        h.UntilNextAttempt().ShouldBeNull();
    }

    [Fact]
    public void Two_abandoned_disable_until_restart()
    {
        var (h, _) = Make();
        h.Report(Fail(ShellFailure.Abandoned));
        h.State.ShouldNotBe(ShellHealthState.DisabledUntilRestart);
        h.Report(Fail(ShellFailure.Abandoned));
        h.State.ShouldBe(ShellHealthState.DisabledUntilRestart);
        h.ReasonCode.ShouldBe("shell-abandoned");
    }

    [Fact]
    public void TaskbarCreated_does_not_clear_disabled()
    {
        var (h, _) = Make();
        h.Report(Fail(ShellFailure.Unsupported));
        h.OnTaskbarCreated();
        h.State.ShouldBe(ShellHealthState.DisabledUntilRestart);
        h.CanAttempt().ShouldBeFalse();
    }

    [Fact]
    public void TaskbarCreated_clears_backoff_and_cooldown_and_invalidates()
    {
        var (h, _) = Make();
        h.Report(Fail(ShellFailure.NotReady));
        h.Report(Fail(ShellFailure.NotReady));
        h.CanAttempt().ShouldBeFalse();
        h.OnTaskbarCreated();
        h.CanAttempt().ShouldBeTrue();
        h.NeedsInvalidate.ShouldBeTrue();
        h.Report(Fail(ShellFailure.NotReady));
        h.UntilNextAttempt()!.Value.TotalSeconds.ShouldBe(2);

        h.Report(Fail(ShellFailure.Timeout));
        h.Report(Fail(ShellFailure.Timeout));
        h.Report(Fail(ShellFailure.Timeout));
        h.State.ShouldBe(ShellHealthState.CoolingDown);
        h.OnTaskbarCreated();
        h.CanAttempt().ShouldBeTrue();
    }

    [Fact]
    public void Reason_codes_are_fixed_tokens()
    {
        var (h, _) = Make();
        h.Report(Fail(ShellFailure.NotReady));
        h.ReasonCode.ShouldBe("shell-not-ready");
    }

    [Fact]
    public void Refused_does_not_change_state()
    {
        var (h, _) = Make();
        h.Report(Fail(ShellFailure.Refused));
        h.State.ShouldBe(ShellHealthState.Healthy);
    }
}

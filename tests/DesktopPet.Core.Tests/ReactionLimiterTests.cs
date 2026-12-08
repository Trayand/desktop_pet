using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class ReactionLimiterTests
{
    private static TimeSpan M(double minutes) => TimeSpan.FromMinutes(minutes);

    [Fact]
    public void Kinds_are_exactly_the_closed_set()
    {
        Enum.GetNames<ReactionKind>().ShouldBe(new[] { "MorningGreeting", "NightGreeting", "LowBattery", "WindowBurst", "WindowClosed" });
    }

    [Fact]
    public void WindowClosed_shares_the_windows_limiter_with_WindowBurst()
    {
        var l = new ReactionLimiter();
        l.TryAcquire(ReactionKind.WindowBurst, M(0)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowClosed, M(14.9)).ShouldBeFalse();
        l.TryAcquire(ReactionKind.WindowClosed, M(15)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowBurst, M(29.9)).ShouldBeFalse();
        l.TryAcquire(ReactionKind.WindowBurst, M(30)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowClosed, M(45)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowClosed, M(59)).ShouldBeFalse(); // 4 per hour
        l.TryAcquire(ReactionKind.WindowClosed, M(60)).ShouldBeTrue();
    }

    [Fact]
    public void Constants_match_the_decisions()
    {
        ReactionLimiter.GlobalPerHour.ShouldBe(6);
        ReactionLimiter.BatteryCooldown.ShouldBe(TimeSpan.FromHours(2));
        ReactionLimiter.WindowCooldown.ShouldBe(TimeSpan.FromMinutes(15));
        ReactionLimiter.WindowPerHour.ShouldBe(4);
    }

    [Fact]
    public void Seventh_grant_in_an_hour_is_denied()
    {
        var l = new ReactionLimiter();
        for (var i = 0; i < 6; i++) l.TryAcquire(ReactionKind.MorningGreeting, M(i)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.NightGreeting, M(7)).ShouldBeFalse();
    }

    [Fact]
    public void Denied_call_consumes_no_budget_and_oldest_grant_expires_at_sixty_minutes()
    {
        var l = new ReactionLimiter();
        for (var i = 0; i < 6; i++) l.TryAcquire(ReactionKind.MorningGreeting, M(i)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.NightGreeting, M(10)).ShouldBeFalse();
        l.TryAcquire(ReactionKind.NightGreeting, M(59)).ShouldBeFalse();
        l.TryAcquire(ReactionKind.NightGreeting, M(60)).ShouldBeTrue();
        // grants were at 1..5 and 60: six in the hour, so the next is denied until grant 1 expires at 61
        l.TryAcquire(ReactionKind.NightGreeting, M(60.5)).ShouldBeFalse();
        l.TryAcquire(ReactionKind.NightGreeting, M(61)).ShouldBeTrue();
    }

    [Fact]
    public void Battery_second_grant_within_two_hours_is_denied_and_allowed_at_exactly_two_hours()
    {
        var l = new ReactionLimiter();
        l.TryAcquire(ReactionKind.LowBattery, M(0)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.LowBattery, M(119)).ShouldBeFalse();
        l.TryAcquire(ReactionKind.LowBattery, M(120)).ShouldBeTrue();
    }

    [Fact]
    public void Window_second_grant_within_fifteen_minutes_is_denied_and_allowed_at_fifteen()
    {
        var l = new ReactionLimiter();
        l.TryAcquire(ReactionKind.WindowBurst, M(0)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowBurst, M(14.9)).ShouldBeFalse();
        l.TryAcquire(ReactionKind.WindowBurst, M(15)).ShouldBeTrue();
    }

    [Fact]
    public void Window_at_most_four_in_a_rolling_hour()
    {
        var l = new ReactionLimiter();
        l.TryAcquire(ReactionKind.WindowBurst, M(0)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowBurst, M(15)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowBurst, M(30)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowBurst, M(45)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowBurst, M(59)).ShouldBeFalse();
        l.TryAcquire(ReactionKind.WindowBurst, M(60)).ShouldBeTrue();
    }

    [Fact]
    public void Greetings_have_no_per_kind_limit()
    {
        var l = new ReactionLimiter();
        l.TryAcquire(ReactionKind.MorningGreeting, M(0)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.MorningGreeting, M(0)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.NightGreeting, M(0)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.NightGreeting, M(0)).ShouldBeTrue();
    }

    [Fact]
    public void Greetings_count_toward_the_global_budget()
    {
        var l = new ReactionLimiter();
        for (var i = 0; i < 5; i++) l.TryAcquire(ReactionKind.MorningGreeting, M(0)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.LowBattery, M(1)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.WindowBurst, M(2)).ShouldBeFalse();
    }

    [Fact]
    public void Denied_by_kind_cooldown_does_not_consume_global_budget()
    {
        var l = new ReactionLimiter();
        l.TryAcquire(ReactionKind.LowBattery, M(0)).ShouldBeTrue();
        for (var i = 0; i < 20; i++) l.TryAcquire(ReactionKind.LowBattery, M(1 + i)).ShouldBeFalse();
        for (var i = 0; i < 5; i++) l.TryAcquire(ReactionKind.NightGreeting, M(30)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.NightGreeting, M(30)).ShouldBeFalse();
    }

    [Fact]
    public void Denied_by_global_budget_does_not_start_a_kind_cooldown()
    {
        var l = new ReactionLimiter();
        for (var i = 0; i < 6; i++) l.TryAcquire(ReactionKind.MorningGreeting, M(0)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.LowBattery, M(1)).ShouldBeFalse();
        l.TryAcquire(ReactionKind.LowBattery, M(60)).ShouldBeTrue();
    }

    [Fact]
    public void Time_going_backwards_never_grants_extra_and_never_throws()
    {
        var l = new ReactionLimiter();
        l.TryAcquire(ReactionKind.LowBattery, M(100)).ShouldBeTrue();
        Should.NotThrow(() => l.TryAcquire(ReactionKind.LowBattery, M(10))).ShouldBeFalse();
        for (var i = 0; i < 4; i++) l.TryAcquire(ReactionKind.MorningGreeting, M(50)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.NightGreeting, M(40)).ShouldBeTrue();
        l.TryAcquire(ReactionKind.NightGreeting, M(40)).ShouldBeFalse();
    }
}

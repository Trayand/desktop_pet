using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class NeedsTrackerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static NeedsTracker Make(Needs? n = null, double scale = 1.0) => new(n ?? new Needs(70, 70, 70), T0, null, scale);

    [Fact]
    public void Awake_hour()
    {
        var t = Make(); t.Advance(T0.AddMinutes(60)); // owner feedback: awake hunger -30/h (was -12/h)
        t.Current.Hunger.ShouldBe(40, 1e-6); t.Current.Energy.ShouldBe(62, 1e-6); t.Current.Happiness.ShouldBe(64, 1e-6);
    }

    [Fact]
    public void Gap_90s_equals_linear()
    {
        var t = Make(); t.Advance(T0.AddSeconds(90));
        t.Current.Hunger.ShouldBe(70 - 30 * 90 / 3600.0, 1e-9);
    }

    [Fact]
    public void SetMode_integrates_old_mode_first()
    {
        var t = Make(); t.SetMode(T0.AddMinutes(30), NeedsMode.Napping);
        t.Current.Hunger.ShouldBe(55, 1e-6);
        t.Advance(T0.AddMinutes(60));
        t.Current.Hunger.ShouldBe(52, 1e-6);
        t.Current.Energy.ShouldBe(69, 1e-6);
    }

    [Fact]
    public void Gap_capped_to_8h()
    {
        var a = Make(); a.Advance(T0.AddDays(2));
        var b = Make(); b.Advance(T0.AddHours(8));
        a.Current.ShouldBe(b.Current);
    }

    [Fact]
    public void Sleep_from_20_for_60_min()
    {
        var t = Make(new Needs(70, 20, 70));
        t.BeginSleep(T0);
        t.Advance(T0.AddMinutes(60));
        t.Current.Energy.ShouldBe(50, 1e-6);
        t.Current.Hunger.ShouldBe(64, 1e-6);
        t.SleepWakeDue.ShouldBeTrue();
    }

    [Fact]
    public void Sleep_from_80_wakes_near_20_min()
    {
        var t = Make(new Needs(70, 80, 70));
        t.BeginSleep(T0);
        t.Advance(T0.AddMinutes(15)); t.SleepWakeDue.ShouldBeFalse();
        t.Advance(T0.AddMinutes(21)); t.SleepWakeDue.ShouldBeTrue();
        t.UntilSleepWake().ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void UntilSleepWake_null_when_awake()
    {
        Make().UntilSleepWake().ShouldBeNull();
    }

    [Fact]
    public void Food_expires_at_30_min()
    {
        var t = Make(); t.PlaceFood(T0);
        t.HasFood.ShouldBeTrue();
        t.ExpireFood(T0.AddMinutes(29)).ShouldBeFalse();
        t.ExpireFood(T0.AddMinutes(30)).ShouldBeTrue();
        t.HasFood.ShouldBeFalse();
    }

    [Fact]
    public void Feed_adds_35_clamped_and_clears_food()
    {
        var t = Make(new Needs(80, 70, 70)); t.PlaceFood(T0); t.Feed();
        t.Current.Hunger.ShouldBe(100); t.HasFood.ShouldBeFalse();
        var u = Make(new Needs(20, 70, 70)); u.Feed(); u.Current.Hunger.ShouldBe(55);
    }

    [Fact]
    public void Pet_cap_three_per_10_min()
    {
        var t = Make(new Needs(70, 70, 10));
        t.Pet(T0).ShouldBeTrue(); t.Pet(T0.AddMinutes(1)).ShouldBeTrue(); t.Pet(T0.AddMinutes(2)).ShouldBeTrue();
        t.Pet(T0.AddMinutes(3)).ShouldBeFalse();
        t.Current.Happiness.ShouldBe(40);
        t.Pet(T0.AddMinutes(10)).ShouldBeTrue();
    }

    [Fact]
    public void TimeScale_60()
    {
        var t = Make(scale: 60); t.Advance(T0.AddSeconds(60));
        var u = Make(); u.Advance(T0.AddSeconds(3600));
        t.Current.Hunger.ShouldBe(u.Current.Hunger, 1e-6);
        t.Current.Energy.ShouldBe(u.Current.Energy, 1e-6);
    }

    [Fact]
    public void Restore_applies_decay_and_welcome()
    {
        var t = NeedsTracker.Restore(new Needs(80, 10, 80), T0, T0.AddDays(3), out var gap, out var welcome);
        gap.ShouldBe(TimeSpan.FromDays(3)); welcome.ShouldBeTrue();
        t.Current.Hunger.ShouldBe(32, 1e-6); t.Current.Energy.ShouldBe(100, 1e-6);
    }

    [Fact]
    public void Restore_null_or_future_is_zero_gap()
    {
        var n = new Needs(80, 10, 80);
        var a = NeedsTracker.Restore(n, null, T0, out var g1, out var w1);
        g1.ShouldBe(TimeSpan.Zero); w1.ShouldBeFalse(); a.Current.ShouldBe(n);
        var b = NeedsTracker.Restore(n, T0.AddHours(5), T0, out var g2, out var w2);
        g2.ShouldBe(TimeSpan.Zero); w2.ShouldBeFalse(); b.Current.ShouldBe(n);
    }

    [Fact]
    public void Restore_passes_timescale()
    {
        var t = NeedsTracker.Restore(new Needs(70, 70, 70), null, T0, out _, out _, timeScale: 60);
        t.Advance(T0.AddSeconds(60));
        t.Current.Hunger.ShouldBe(40, 1e-6);
    }
}

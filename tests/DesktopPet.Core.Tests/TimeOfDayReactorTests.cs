using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class TimeOfDayReactorTests
{
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    private static DateTimeOffset U(int day, int h, int m, int s = 0) =>
        new(2026, 6, day, h, m, s, TimeSpan.Zero);

    private static DateTimeOffset Local(TimeZoneInfo zone, int y, int mo, int d, int h, int mi)
    {
        var dt = new DateTime(y, mo, d, h, mi, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(dt, zone.GetUtcOffset(dt));
    }

    [Fact]
    public void Morning_fires_when_boundary_is_crossed_while_running()
    {
        var r = new TimeOfDayReactor(U(1, 5, 59), Utc);
        r.Poll(U(1, 6, 0), false).ShouldBe(ReactionKind.MorningGreeting);
    }

    [Fact]
    public void Never_fires_twice()
    {
        var r = new TimeOfDayReactor(U(1, 5, 59), Utc);
        r.Poll(U(1, 6, 0), false).ShouldBe(ReactionKind.MorningGreeting);
        r.Poll(U(1, 6, 0, 5), false).ShouldBeNull();
    }

    [Fact]
    public void No_launch_greeting()
    {
        var r = new TimeOfDayReactor(U(1, 7, 0), Utc);
        r.Poll(U(1, 7, 0, 1), false).ShouldBeNull();
    }

    [Fact]
    public void Night_fires_at_twenty_two()
    {
        var r = new TimeOfDayReactor(U(1, 21, 59), Utc);
        r.Poll(U(1, 22, 0, 30), false).ShouldBe(ReactionKind.NightGreeting);
    }

    [Fact]
    public void Suppressed_boundary_is_dropped_never_deferred()
    {
        var r = new TimeOfDayReactor(U(1, 5, 59), Utc);
        r.Poll(U(1, 6, 0), true).ShouldBeNull();
        r.Poll(U(1, 6, 1), false).ShouldBeNull();
    }

    [Fact]
    public void Ten_minutes_late_after_a_gap_still_fires()
    {
        var r = new TimeOfDayReactor(U(1, 21, 0), Utc);
        r.Poll(U(1, 22, 10), false).ShouldBe(ReactionKind.NightGreeting);
    }

    [Fact]
    public void Sixteen_minutes_late_is_dropped_and_stays_consumed()
    {
        var r = new TimeOfDayReactor(U(1, 21, 0), Utc);
        r.Poll(U(1, 22, 16), false).ShouldBeNull();
        r.Poll(U(1, 22, 17), false).ShouldBeNull();
        r.UntilNextBoundary(U(1, 22, 17)).ShouldBe(TimeSpan.FromHours(7) + TimeSpan.FromMinutes(43));
    }

    [Fact]
    public void Gap_spanning_night_and_morning_fires_only_morning()
    {
        var r = new TimeOfDayReactor(U(1, 21, 0), Utc);
        r.Poll(U(2, 6, 5), false).ShouldBe(ReactionKind.MorningGreeting);
        r.Poll(U(2, 6, 6), false).ShouldBeNull();
    }

    [Fact]
    public void Backward_clock_jump_never_refires_the_same_date_and_kind()
    {
        var r = new TimeOfDayReactor(U(1, 5, 59), Utc);
        r.Poll(U(1, 6, 0), false).ShouldBe(ReactionKind.MorningGreeting);
        r.Poll(U(1, 5, 0), false).ShouldBeNull();
        r.Poll(U(1, 6, 5), false).ShouldBeNull();
    }

    [Fact]
    public void Next_day_fires_again()
    {
        var r = new TimeOfDayReactor(U(1, 5, 59), Utc);
        r.Poll(U(1, 6, 0), false).ShouldBe(ReactionKind.MorningGreeting);
        r.Poll(U(2, 6, 0), false).ShouldBe(ReactionKind.MorningGreeting);
    }

    [Fact]
    public void UntilNextBoundary_values()
    {
        var r = new TimeOfDayReactor(U(1, 4, 0), Utc);
        r.UntilNextBoundary(U(1, 5, 0)).ShouldBe(TimeSpan.FromHours(1));
        r.UntilNextBoundary(U(1, 6, 0)).ShouldBe(TimeSpan.Zero);
        r.Poll(U(1, 6, 0), false).ShouldBe(ReactionKind.MorningGreeting);
        r.UntilNextBoundary(U(1, 6, 0)).ShouldBe(TimeSpan.FromHours(16));
        r.Poll(U(1, 22, 30), false).ShouldBeNull();
        r.UntilNextBoundary(U(1, 22, 30)).ShouldBe(TimeSpan.FromHours(7) + TimeSpan.FromMinutes(30));
    }

    [Fact]
    public void UntilNextBoundary_is_never_zero_or_negative_right_after_a_poll()
    {
        var rng = new Random(12345);
        var start = U(1, 0, 0);
        var r = new TimeOfDayReactor(start, Utc);
        var t = start;
        for (var i = 0; i < 1000; i++)
        {
            t = t.AddSeconds(rng.Next(1, 3 * 24 * 3600 / 100));
            r.Poll(t, rng.Next(2) == 0);
            r.UntilNextBoundary(t)!.Value.ShouldBeGreaterThan(TimeSpan.Zero);
        }
        // random (non monotone) instants as well
        for (var i = 0; i < 1000; i++)
        {
            var any = start.AddSeconds(rng.Next(0, 3 * 24 * 3600));
            r.Poll(any, rng.Next(2) == 0);
            r.UntilNextBoundary(any)!.Value.ShouldBeGreaterThan(TimeSpan.Zero);
        }
    }

    [Fact]
    public void Dst_spring_forward_uses_real_elapsed_time()
    {
        var pst = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
        var from = Local(pst, 2026, 3, 7, 22, 1);
        var morning = Local(pst, 2026, 3, 8, 6, 0);
        var r = new TimeOfDayReactor(from, pst);
        var expected = morning.ToUniversalTime() - from.ToUniversalTime();
        expected.ShouldBe(TimeSpan.FromHours(6) + TimeSpan.FromMinutes(59));
        r.UntilNextBoundary(from).ShouldBe(expected);
        // from 21:59 the next boundary is the 22:00 night one, one minute away
        var early = Local(pst, 2026, 3, 7, 21, 59);
        new TimeOfDayReactor(early, pst).UntilNextBoundary(early).ShouldBe(TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void Dst_fall_back_uses_real_elapsed_time()
    {
        var pst = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
        var from = Local(pst, 2026, 10, 31, 22, 1);
        var morning = Local(pst, 2026, 11, 1, 6, 0);
        var r = new TimeOfDayReactor(from, pst);
        var expected = morning.ToUniversalTime() - from.ToUniversalTime();
        expected.ShouldBe(TimeSpan.FromHours(8) + TimeSpan.FromMinutes(59));
        r.UntilNextBoundary(from).ShouldBe(expected);
    }

    [Fact]
    public void Morning_fires_through_the_dst_change_day()
    {
        var pst = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
        var r = new TimeOfDayReactor(Local(pst, 2026, 3, 8, 5, 0), pst);
        r.Poll(Local(pst, 2026, 3, 8, 6, 0), false).ShouldBe(ReactionKind.MorningGreeting);
    }

    // --- Playful folder source scan (D-17 / T-10-03-01); re-run when files are added ---

    [Fact]
    public void Playful_sources_are_pure_and_text_free()
    {
        var dir = Path.Combine(FindRepoRoot(), "src", "DesktopPet.Core", "Playful");
        var files = Directory.GetFiles(dir, "*.cs");
        files.Length.ShouldBeGreaterThanOrEqualTo(3);
        string[] forbidden =
        {
            "DateTime.Now", "DateTime.UtcNow", "DateTimeOffset.Now", "DateTimeOffset.UtcNow", "Stopwatch",
            "Environment.", "Random.Shared", "DllImport", "Avalonia", "GetWindowText", "ProcessName",
        };
        foreach (var f in files)
        {
            var text = File.ReadAllText(f);
            foreach (var bad in forbidden)
                text.Contains(bad, StringComparison.Ordinal).ShouldBeFalse($"{Path.GetFileName(f)} contains {bad}");
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }
}

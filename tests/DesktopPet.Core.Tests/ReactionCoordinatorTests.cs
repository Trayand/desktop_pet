using System.Reflection;
using DesktopPet.Core;
using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>10-10 Task 1: the pure reaction coordinator on fake clocks (D-06, D-07, D-08, D-11, D-14, D-17, D-21).</summary>
public class ReactionCoordinatorTests
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly ReactionSettings AllOn = new(true, true, true);
    private static readonly ReactionGates Open = default;
    private static readonly long[] None = Array.Empty<long>();

    private static ReactionCoordinator Make() => new(Noon, TimeZoneInfo.Utc);
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);
    private static DateTimeOffset At(int day, int h, int m) => new(2026, 11, day, h, m, 0, TimeSpan.Zero);

    private static ReactionGates Gate(int index) => index switch
    {
        0 => Open with { Fullscreen = true },
        1 => Open with { Hidden = true },
        2 => Open with { PanicLatched = true },
        3 => Open with { Paused = true },
        4 => Open with { Away = true },
        5 => Open with { DraggingOrPressed = true },
        6 => Open with { Gliding = true },
        7 => Open with { NappingOrSleepingOrEating = true },
        8 => Open with { PrankBusy = true },
        9 => Open with { IconHold = true },
        _ => Open with { Frozen = true },
    };

    private static ReactionPlan? WindowBurst(ReactionCoordinator c, TimeSpan t, long first, ReactionSettings s, ReactionGates g)
    {
        long[] ids = { first, first + 1, first + 2 };
        return c.OnWindows(ids, ids, t, s, g);
    }

    private static ReactionCoordinator SeededWindows()
    {
        var c = Make();
        c.OnWindows(new long[] { 1 }, new long[] { 1 }, S(0), AllOn, Open).ShouldBeNull(); // seed
        return c;
    }

    // ------------------------------------------------------------ plan mapping

    [Fact]
    public void Morning_boundary_gives_GoodMorning_without_emote()
    {
        var c = Make();
        c.PollTime(At(3, 22, 0), S(1), AllOn, Open).ShouldNotBeNull().ShouldBe(new ReactionPlan(ReactionKind.NightGreeting, BubbleKey.GoodNight, null));
        var m = c.PollTime(At(4, 6, 0), S(2), AllOn, Open);
        m.ShouldBe(new ReactionPlan(ReactionKind.MorningGreeting, BubbleKey.GoodMorning, null));
    }

    [Fact]
    public void Night_boundary_gives_GoodNight_without_emote()
    {
        var c = Make();
        var p = c.PollTime(At(3, 22, 0), S(1), AllOn, Open);
        p.ShouldBe(new ReactionPlan(ReactionKind.NightGreeting, BubbleKey.GoodNight, null));
        p!.Value.Emote.ShouldBeNull();
    }

    [Fact]
    public void Low_battery_gives_a_bubble_without_emote()
    {
        var c = Make();
        var p = c.OnBatteryReading(new BatteryReading(0, 4, 15), S(10), AllOn, Open);
        p.ShouldBe(new ReactionPlan(ReactionKind.LowBattery, BubbleKey.LowBattery, null));
    }

    [Fact]
    public void Window_burst_is_an_exclaim_emote_and_never_a_bubble()
    {
        var c = SeededWindows();
        var p = WindowBurst(c, S(10), 100, AllOn, Open);
        p.ShouldBe(new ReactionPlan(ReactionKind.WindowBurst, null, Emote.Exclaim));
        p!.Value.Bubble.ShouldBeNull();
    }

    // ------------------------------------------------------------ gates and settings

    [Fact]
    public void Open_gates_are_not_blocked_and_default_gates_equal_open()
    {
        Open.Blocked.ShouldBeFalse();
        for (var i = 0; i < 11; i++) Gate(i).Blocked.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void Each_closed_gate_silences_time_of_day(int gate)
    {
        Make().PollTime(At(3, 22, 0), S(1), AllOn, Gate(gate)).ShouldBeNull();
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void Each_closed_gate_silences_battery_and_refuses_the_read(int gate)
    {
        var c = Make();
        c.BatteryReadDue(S(0), AllOn, Gate(gate)).ShouldBeFalse();
        c.OnBatteryReading(new BatteryReading(0, 4, 10), S(1), AllOn, Gate(gate)).ShouldBeNull();
        // the refused call did not start the cache window, and the discharge was not consumed
        c.BatteryReadDue(S(2), AllOn, Open).ShouldBeTrue();
        c.OnBatteryReading(new BatteryReading(0, 4, 10), S(3), AllOn, Open).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void Each_closed_gate_silences_the_window_burst(int gate)
    {
        var c = SeededWindows();
        WindowBurst(c, S(10), 100, AllOn, Gate(gate)).ShouldBeNull();
    }

    [Fact]
    public void Settings_off_silence_each_kind()
    {
        var off = new ReactionSettings(false, false, false);
        Make().PollTime(At(3, 22, 0), S(1), off, Open).ShouldBeNull();
        var c = Make();
        c.BatteryReadDue(S(0), off, Open).ShouldBeFalse();
        c.OnBatteryReading(new BatteryReading(0, 4, 10), S(1), off, Open).ShouldBeNull();
        var w = SeededWindows();
        WindowBurst(w, S(10), 100, off, Open).ShouldBeNull();
    }

    [Fact]
    public void Windows_reaction_is_silent_when_only_that_setting_is_off()
    {
        var s = AllOn with { Windows = false };
        var c = SeededWindows();
        WindowBurst(c, S(10), 100, s, Open).ShouldBeNull();
    }

    // ------------------------------------------------------------ time of day

    [Fact]
    public void A_suppressed_boundary_is_dropped_and_never_deferred()
    {
        var c = Make();
        c.PollTime(At(3, 22, 0), S(1), AllOn, Gate(1)).ShouldBeNull();    // hidden: dropped
        c.PollTime(At(3, 22, 5), S(6), AllOn, Open).ShouldBeNull();       // later unblocked: not fired
        var c2 = Make();
        c2.PollTime(At(3, 22, 0), S(1), new ReactionSettings(false, true, true), Open).ShouldBeNull();
        c2.PollTime(At(3, 22, 1), S(2), AllOn, Open).ShouldBeNull();
    }

    [Fact]
    public void Time_of_day_fires_once_at_each_boundary_and_never_at_construction()
    {
        var c = Make();
        c.PollTime(Noon, S(0), AllOn, Open).ShouldBeNull();
        c.PollTime(At(3, 21, 59), S(1), AllOn, Open).ShouldBeNull();
        c.PollTime(At(3, 22, 0), S(2), AllOn, Open)!.Value.Kind.ShouldBe(ReactionKind.NightGreeting);
        c.PollTime(At(3, 22, 1), S(3), AllOn, Open).ShouldBeNull();
        c.PollTime(At(4, 5, 59), S(4), AllOn, Open).ShouldBeNull();
        c.PollTime(At(4, 6, 0), S(5), AllOn, Open)!.Value.Kind.ShouldBe(ReactionKind.MorningGreeting);
        c.PollTime(At(4, 6, 1), S(6), AllOn, Open).ShouldBeNull();
    }

    [Fact]
    public void A_clock_that_starts_after_a_boundary_does_not_greet_at_launch()
    {
        var c = new ReactionCoordinator(At(3, 22, 30), TimeZoneInfo.Utc);
        c.PollTime(At(3, 22, 31), S(1), AllOn, Open).ShouldBeNull();
    }

    // ------------------------------------------------------------ global budget

    [Fact]
    public void Seventh_reaction_within_an_hour_is_denied()
    {
        var c = SeededWindows();
        // the window kind is limited to 4 per hour and a 15 minute cooldown, so use time and battery plus windows
        c.PollTime(At(3, 22, 0), S(1), AllOn, Open).ShouldNotBeNull();                                  // 1
        c.OnBatteryReading(new BatteryReading(0, 4, 10), S(2), AllOn, Open).ShouldNotBeNull();           // 2
        WindowBurst(c, S(3), 100, AllOn, Open).ShouldNotBeNull();                                       // 3
        c.PollTime(At(4, 6, 0), S(4), AllOn, Open).ShouldNotBeNull();                                   // 4
        c.OnBatteryReading(new BatteryReading(1, 8, 100), S(5), AllOn, Open).ShouldBeNull();             // AC re-arm
        c.PollTime(At(4, 22, 0), S(6), AllOn, Open).ShouldNotBeNull();                                  // 5
        c.PollTime(At(5, 6, 0), S(7), AllOn, Open).ShouldNotBeNull();                                   // 6
        c.PollTime(At(5, 22, 0), S(8), AllOn, Open).ShouldBeNull();                                     // 7th denied
        c.PollTime(At(6, 6, 0), S(3700), AllOn, Open).ShouldNotBeNull();                                // an hour later it fits again
    }

    // ------------------------------------------------------------ battery

    [Fact]
    public void Battery_read_is_due_first_then_only_after_five_minutes()
    {
        var c = Make();
        c.BatteryReadDue(S(0), AllOn, Open).ShouldBeTrue();
        c.BatteryReadDue(S(1), AllOn, Open).ShouldBeFalse();
        c.BatteryReadDue(S(299), AllOn, Open).ShouldBeFalse();   // 4:59
        c.BatteryReadDue(S(300), AllOn, Open).ShouldBeTrue();    // 5:00
        c.BatteryReadDue(S(301), AllOn, Open).ShouldBeFalse();
    }

    [Fact]
    public void Battery_read_with_setting_off_does_not_start_the_cache()
    {
        var c = Make();
        c.BatteryReadDue(S(0), AllOn with { Battery = false }, Open).ShouldBeFalse();
        c.BatteryReadDue(S(1), AllOn, Open).ShouldBeTrue();
    }

    [Theory]
    [InlineData((byte)128)]
    [InlineData((byte)255)]
    public void Unknown_or_no_battery_never_reacts(byte flag)
    {
        Make().OnBatteryReading(new BatteryReading(0, flag, 5), S(1), AllOn, Open).ShouldBeNull();
    }

    [Fact]
    public void Battery_fires_once_per_discharge()
    {
        var c = Make();
        c.OnBatteryReading(new BatteryReading(0, 4, 20), S(1), AllOn, Open).ShouldNotBeNull();
        c.OnBatteryReading(new BatteryReading(0, 4, 15), S(400), AllOn, Open).ShouldBeNull();
        c.OnBatteryReading(new BatteryReading(0, 4, 90), S(800), AllOn, Open).ShouldBeNull(); // re-armed at 35+
    }

    [Fact]
    public void A_second_discharge_within_two_hours_is_denied_but_later_is_allowed()
    {
        var c = Make();
        c.OnBatteryReading(new BatteryReading(0, 4, 19), S(0), AllOn, Open).ShouldNotBeNull();
        c.OnBatteryReading(new BatteryReading(1, 8, 50), S(600), AllOn, Open).ShouldBeNull();   // charging re-arms
        c.OnBatteryReading(new BatteryReading(0, 4, 18), S(1200), AllOn, Open).ShouldBeNull();  // 20 min: cooldown
        c.OnBatteryReading(new BatteryReading(1, 8, 50), S(1300), AllOn, Open).ShouldBeNull();
        c.OnBatteryReading(new BatteryReading(0, 4, 18), S(7300), AllOn, Open).ShouldNotBeNull(); // over 2 h
    }

    // ------------------------------------------------------------ windows

    [Fact]
    public void Three_new_windows_within_five_seconds_fire_once()
    {
        var c = SeededWindows();
        WindowBurst(c, S(10), 100, AllOn, Open).ShouldNotBeNull();
        WindowBurst(c, S(11), 200, AllOn, Open).ShouldBeNull(); // 15 minute cooldown
    }

    [Fact]
    public void Two_new_windows_do_not_fire()
    {
        var c = SeededWindows();
        c.OnWindows(new long[] { 1, 5, 6 }, new long[] { 1, 5, 6 }, S(10), AllOn, Open).ShouldBeNull();
    }

    [Fact]
    public void New_windows_spread_beyond_five_seconds_do_not_fire()
    {
        var c = SeededWindows();
        c.OnWindows(new long[] { 1, 5, 6 }, new long[] { 1, 5, 6 }, S(10), AllOn, Open).ShouldBeNull();
        c.OnWindows(new long[] { 1, 5, 6, 7 }, new long[] { 1, 5, 6, 7 }, S(20), AllOn, Open).ShouldBeNull();
    }

    [Fact]
    public void Closing_windows_gives_no_reaction()
    {
        var c = SeededWindows();
        c.OnWindows(None, None, S(10), AllOn, Open).ShouldBeNull();
    }

    [Fact]
    public void Windows_off_or_gated_still_remember_ids_so_enabling_later_does_not_report_old_windows()
    {
        var c = SeededWindows();
        WindowBurst(c, S(10), 100, AllOn with { Windows = false }, Open).ShouldBeNull();
        // the same three are now known: showing them again after enabling counts nothing
        long[] ids = { 100, 101, 102 };
        c.OnWindows(ids, ids, S(20), AllOn, Open).ShouldBeNull();

        var g = SeededWindows();
        WindowBurst(g, S(10), 300, AllOn, Gate(0)).ShouldBeNull();
        long[] ids2 = { 300, 301, 302 };
        g.OnWindows(ids2, ids2, S(20), AllOn, Open).ShouldBeNull();
    }

    [Fact]
    public void Settle_makes_the_next_two_seconds_of_new_ids_count_zero()
    {
        var c = SeededWindows();
        c.NoteSettle(S(10));
        WindowBurst(c, S(11), 100, AllOn, Open).ShouldBeNull();
        WindowBurst(c, S(12.5), 200, AllOn, Open).ShouldNotBeNull(); // quiet window over: 3 new ids fire
    }

    [Fact]
    public void Non_countable_ids_are_remembered_but_do_not_count()
    {
        var c = SeededWindows();
        long[] all = { 1, 10, 11, 12 };
        c.OnWindows(all, new long[] { 1 }, S(10), AllOn, Open).ShouldBeNull();
        // the tool windows turning countable later are not new
        c.OnWindows(all, all, S(11), AllOn, Open).ShouldBeNull();
    }

    // ------------------------------------------------------------ window closes

    private static ReactionCoordinator SeededWithOpenWindows()
    {
        var c = Make();
        long[] ids = { 1, 2, 3, 4, 5, 6 };
        c.OnWindows(ids, ids, S(0), AllOn, Open).ShouldBeNull(); // seed
        return c;
    }

    private static ReactionPlan? Close3(ReactionCoordinator c, TimeSpan t, long first, ReactionSettings s, ReactionGates g)
    {
        c.OnWindowClosed(first, t, s, g).ShouldBeNull();
        c.OnWindowClosed(first + 1, t + S(1), s, g).ShouldBeNull();
        return c.OnWindowClosed(first + 2, t + S(2), s, g);
    }

    [Fact]
    public void Three_counted_closes_give_an_exclaim_emote_without_a_bubble()
    {
        var c = SeededWithOpenWindows();
        Close3(c, S(10), 1, AllOn, Open).ShouldBe(new ReactionPlan(ReactionKind.WindowClosed, null, Emote.Exclaim));
    }

    [Fact]
    public void Closes_of_never_seen_windows_do_not_count()
    {
        var c = SeededWithOpenWindows();
        Close3(c, S(10), 100, AllOn, Open).ShouldBeNull();
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void Each_closed_gate_silences_the_window_close_reaction(int gate)
    {
        var c = SeededWithOpenWindows();
        Close3(c, S(10), 1, AllOn, Gate(gate)).ShouldBeNull();
    }

    [Fact]
    public void Closes_while_off_or_gated_are_forgotten_and_never_count_later()
    {
        var c = SeededWithOpenWindows();
        Close3(c, S(10), 1, AllOn with { Windows = false }, Open).ShouldBeNull();
        // ids 1..3 were forgotten: closing them again counts nothing
        Close3(c, S(12), 1, AllOn, Open).ShouldBeNull();
        // ids 4..6 still known and count
        Close3(c, S(14), 4, AllOn, Open).ShouldNotBeNull();
    }

    [Fact]
    public void Open_and_close_bursts_share_the_windows_cooldown()
    {
        var c = SeededWithOpenWindows();
        WindowBurst(c, S(10), 100, AllOn, Open).ShouldNotBeNull();
        Close3(c, S(20), 1, AllOn, Open).ShouldBeNull(); // 15 minute cooldown
    }

    // ------------------------------------------------------------ shape

    [Fact]
    public void Public_surface_has_no_string_object_or_WindowFacts_member()
    {
        var banned = new[] { typeof(string), typeof(object), typeof(WindowFacts), typeof(IEnumerable<WindowFacts>), typeof(IReadOnlyList<WindowFacts>) };
        foreach (var type in new[] { typeof(ReactionCoordinator), typeof(ReactionPlan), typeof(ReactionSettings), typeof(ReactionGates) })
        {
            foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                // Compiler-generated record plumbing (ToString, Equals(object), GetHashCode, Deconstruct) is exempt.
                if (m.Name is "ToString" or "Equals" or "GetHashCode" or "PrintMembers") continue;
                banned.ShouldNotContain(m.ReturnType, type.Name + "." + m.Name);
                foreach (var p in m.GetParameters()) banned.ShouldNotContain(p.ParameterType, type.Name + "." + m.Name);
            }
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                banned.ShouldNotContain(p.PropertyType, type.Name + "." + p.Name);
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                banned.ShouldNotContain(f.FieldType, type.Name + "." + f.Name);
            foreach (var c in type.GetConstructors())
                foreach (var p in c.GetParameters()) banned.ShouldNotContain(p.ParameterType, type.Name + " ctor");
        }
    }

    [Fact]
    public void Source_contains_no_clock_environment_random_or_text_apis()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) dir = dir.Parent;
        dir.ShouldNotBeNull();
        var text = File.ReadAllText(Path.Combine(dir!.FullName, "src", "DesktopPet.Core", "Playful", "ReactionCoordinator.cs"));
        foreach (var t in new[] { "DateTime.Now", "DateTimeOffset.Now", "Stopwatch", "Environment.", "Random.Shared", "GetWindowText", "ProcessName" })
            text.ShouldNotContain(t);
    }
}

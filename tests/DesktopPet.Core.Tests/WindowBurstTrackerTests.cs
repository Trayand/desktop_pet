using System.Reflection;
using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class WindowBurstTrackerTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);
    private static readonly long[] None = Array.Empty<long>();

    // --- WindowIdTracker ---

    [Fact]
    public void First_observation_seeds_and_counts_zero()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1, 2, 3 }, new long[] { 1, 2, 3 }, S(0)).ShouldBe(0);
    }

    [Fact]
    public void New_countable_ids_are_counted_once()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(0));
        t.Observe(new long[] { 1, 2, 3, 4 }, new long[] { 1, 2, 3, 4 }, S(10)).ShouldBe(3);
        t.Observe(new long[] { 1, 2, 3, 4 }, new long[] { 1, 2, 3, 4 }, S(11)).ShouldBe(0);
    }

    [Fact]
    public void Uncloak_is_not_an_opening()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(0));
        t.Observe(new long[] { 1, 7 }, new long[] { 1 }, S(10)).ShouldBe(0);
        t.Observe(new long[] { 1, 7 }, new long[] { 1, 7 }, S(20)).ShouldBe(0);
    }

    [Fact]
    public void Minimize_and_restore_is_not_an_opening()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1, 2 }, new long[] { 1, 2 }, S(0));
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(10)).ShouldBe(0);
        t.Observe(new long[] { 1, 2 }, new long[] { 1, 2 }, S(20)).ShouldBe(0);
    }

    [Fact]
    public void Settle_suppresses_counting_but_remembers_ids()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(0));
        t.NoteSettle(S(10));
        t.Observe(new long[] { 1, 2, 3 }, new long[] { 1, 2, 3 }, S(11)).ShouldBe(0);
        t.Observe(new long[] { 1, 2, 3 }, new long[] { 1, 2, 3 }, S(13)).ShouldBe(0);
        t.Observe(new long[] { 1, 2, 3, 4 }, new long[] { 1, 2, 3, 4 }, S(14)).ShouldBe(1);
    }

    [Fact]
    public void Counting_resumes_after_the_settle_window()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(0));
        t.NoteSettle(S(10));
        t.Observe(new long[] { 1, 2 }, new long[] { 1, 2 }, S(12)).ShouldBe(1);
    }

    [Fact]
    public void Overflow_resets_and_counts_zero_then_reseeds()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(0));
        var many = Enumerable.Range(100, WindowIdTracker.MaxSeen + 1).Select(i => (long)i).ToArray();
        t.Observe(many, many, S(10)).ShouldBe(0);
        t.Observe(new long[] { 5000 }, new long[] { 5000 }, S(20)).ShouldBe(0);
        t.Observe(new long[] { 5000, 5001 }, new long[] { 5000, 5001 }, S(30)).ShouldBe(1);
    }

    // --- WindowBurstTracker ---

    [Fact]
    public void One_plus_one_plus_one_within_five_seconds_fires_on_the_third()
    {
        var b = new WindowBurstTracker();
        b.Observe(1, S(0)).ShouldBeFalse();
        b.Observe(1, S(2)).ShouldBeFalse();
        b.Observe(1, S(4)).ShouldBeTrue();
    }

    [Fact]
    public void Spread_beyond_five_seconds_does_not_fire()
    {
        var b = new WindowBurstTracker();
        b.Observe(1, S(0)).ShouldBeFalse();
        b.Observe(2, S(6)).ShouldBeFalse();
    }

    [Fact]
    public void Exactly_five_seconds_apart_counts_as_within()
    {
        var b = new WindowBurstTracker();
        b.Observe(1, S(0)).ShouldBeFalse();
        b.Observe(2, S(5)).ShouldBeTrue();
    }

    [Fact]
    public void Three_at_once_fires()
    {
        new WindowBurstTracker().Observe(3, S(0)).ShouldBeTrue();
    }

    [Fact]
    public void Same_windows_cannot_fire_twice()
    {
        var b = new WindowBurstTracker();
        b.Observe(3, S(0)).ShouldBeTrue();
        b.Observe(1, S(1)).ShouldBeFalse();
        b.Observe(1, S(2)).ShouldBeFalse();
        b.Observe(1, S(3)).ShouldBeTrue();
    }

    [Fact]
    public void Zero_and_negative_counts_are_ignored()
    {
        var b = new WindowBurstTracker();
        b.Observe(2, S(0)).ShouldBeFalse();
        b.Observe(0, S(1)).ShouldBeFalse();
        b.Observe(-5, S(1)).ShouldBeFalse();
        b.Observe(1, S(2)).ShouldBeTrue();
    }

    [Fact]
    public void Observe_has_no_close_input()
    {
        var m = typeof(WindowBurstTracker).GetMethod(nameof(WindowBurstTracker.Observe))!;
        m.GetParameters().Select(p => p.ParameterType).ShouldBe(new[] { typeof(int), typeof(TimeSpan) });
    }

    // --- closes (2026-12-06 ruling) ---

    [Fact]
    public void NoteClosed_is_false_before_seeding()
    {
        new WindowIdTracker().NoteClosed(1, S(0)).ShouldBeFalse();
    }

    [Fact]
    public void NoteClosed_is_true_once_for_a_countable_id()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1, 2 }, new long[] { 1, 2 }, S(0));
        t.NoteClosed(1, S(10)).ShouldBeTrue();
        t.NoteClosed(1, S(11)).ShouldBeFalse();
    }

    [Fact]
    public void NoteClosed_ignores_unknown_and_cloaked_only_ids()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1, 7 }, new long[] { 1 }, S(0));
        t.NoteClosed(99, S(10)).ShouldBeFalse();
        t.NoteClosed(7, S(10)).ShouldBeFalse();
    }

    [Fact]
    public void NoteClosed_is_false_inside_the_settle_window_but_forgets_the_id()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(0));
        t.NoteSettle(S(10));
        t.NoteClosed(1, S(11)).ShouldBeFalse();
        t.NoteClosed(1, S(20)).ShouldBeFalse();
    }

    [Fact]
    public void A_closed_id_forgotten_can_count_as_a_new_opening()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(0));
        t.NoteClosed(1, S(10)).ShouldBeTrue();
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(20)).ShouldBe(1);
    }

    [Fact]
    public void NoteClosed_is_false_for_an_id_removed_by_overflow()
    {
        var t = new WindowIdTracker();
        t.Observe(new long[] { 1 }, new long[] { 1 }, S(0));
        var many = Enumerable.Range(100, WindowIdTracker.MaxSeen + 1).Select(i => (long)i).ToArray();
        t.Observe(many, many, S(10)).ShouldBe(0);
        t.NoteClosed(1, S(11)).ShouldBeFalse();
        t.NoteClosed(100, S(11)).ShouldBeFalse();
    }

    [Fact]
    public void Three_closes_within_five_seconds_fire_once()
    {
        var b = new WindowBurstTracker();
        b.ObserveClose(S(0)).ShouldBeFalse();
        b.ObserveClose(S(2)).ShouldBeFalse();
        b.ObserveClose(S(4)).ShouldBeTrue();
        b.ObserveClose(S(5)).ShouldBeFalse();
    }

    [Fact]
    public void Two_closes_a_gap_then_one_close_does_not_fire()
    {
        var b = new WindowBurstTracker();
        b.ObserveClose(S(0)).ShouldBeFalse();
        b.ObserveClose(S(1)).ShouldBeFalse();
        b.ObserveClose(S(7)).ShouldBeFalse();
    }

    [Fact]
    public void Closes_and_opens_never_combine()
    {
        var b = new WindowBurstTracker();
        b.Observe(2, S(0)).ShouldBeFalse();
        b.ObserveClose(S(1)).ShouldBeFalse();
        b.ObserveClose(S(2)).ShouldBeFalse();
        b.Observe(1, S(3)).ShouldBeTrue();   // opens: 2 + 1
        b.ObserveClose(S(3)).ShouldBeTrue(); // closes: 3 (opens did not clear them)
    }

    // --- type shape (privacy by type, T-10-03-01) ---

    [Fact]
    public void Public_surface_carries_no_text_or_window_facts()
    {
        var allowed = new HashSet<Type>
        {
            typeof(void), typeof(bool), typeof(int), typeof(long), typeof(TimeSpan),
            typeof(IReadOnlyCollection<long>),
        };
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var type in new[] { typeof(WindowIdTracker), typeof(WindowBurstTracker) })
        {
            foreach (var m in type.GetMethods(flags))
            {
                allowed.ShouldContain(m.ReturnType, $"{type.Name}.{m.Name} return");
                foreach (var p in m.GetParameters()) allowed.ShouldContain(p.ParameterType, $"{type.Name}.{m.Name}({p.Name})");
            }
            foreach (var f in type.GetFields(flags)) allowed.ShouldContain(f.FieldType, $"{type.Name}.{f.Name}");
            foreach (var p in type.GetProperties(flags)) allowed.ShouldContain(p.PropertyType, $"{type.Name}.{p.Name}");
            foreach (var c in type.GetConstructors())
                c.GetParameters().ShouldBeEmpty();
        }
    }
}

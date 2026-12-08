using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class VariantPickerTests
{
    private static readonly VariantDef[] AB = { new("A", "neutral", 3), new("B", "neutral", 1) };

    [Fact]
    public void Same_seed_same_sequence()
    {
        var p1 = new VariantPicker(new Random(42));
        var p2 = new VariantPicker(new Random(42));
        var s1 = Enumerable.Range(0, 50).Select(_ => p1.Pick(AB, "walk", null)).ToList();
        var s2 = Enumerable.Range(0, 50).Select(_ => p2.Pick(AB, "walk", null)).ToList();
        s1.ShouldBe(s2);
    }

    [Fact]
    public void Weights_bias_the_pick_when_repeat_rule_is_not_in_play()
    {
        // Three candidates so the no-repeat rule still leaves a real choice; the heavy one dominates.
        var c = new VariantDef[] { new("A", "neutral", 6), new("B", "neutral", 1), new("C", "neutral", 1) };
        var p = new VariantPicker(new Random(42));
        var counts = new Dictionary<string, int> { ["A"] = 0, ["B"] = 0, ["C"] = 0 };
        for (int i = 0; i < 4000; i++) counts[p.Pick(c, "k", null)!]++;
        counts["A"].ShouldBeGreaterThan(counts["B"]);
        counts["A"].ShouldBeGreaterThan(counts["C"]);
        counts.Values.Sum().ShouldBe(4000);
    }

    [Fact]
    public void Never_repeats_with_two_or_more_candidates()
    {
        var p = new VariantPicker(new Random(7));
        string? prev = null;
        for (int i = 0; i < 500; i++)
        {
            var n = p.Pick(AB, "idle", null);
            n.ShouldNotBe(prev);
            prev = n;
        }
    }

    [Fact]
    public void Single_candidate_returned_every_time()
    {
        var p = new VariantPicker(new Random(1));
        var one = new[] { new VariantDef("only") };
        for (int i = 0; i < 20; i++) p.Pick(one, "idle", null).ShouldBe("only");
    }

    [Fact]
    public void Broken_candidates_are_skipped()
    {
        var p = new VariantPicker(new Random(3));
        var broken = new HashSet<string> { "A" };
        for (int i = 0; i < 20; i++) p.Pick(AB, "idle", broken).ShouldBe("B");
    }

    [Fact]
    public void All_broken_or_empty_returns_null()
    {
        var p = new VariantPicker(new Random(3));
        p.Pick(AB, "idle", new HashSet<string> { "A", "B" }).ShouldBeNull();
        p.Pick(Array.Empty<VariantDef>(), "idle", null).ShouldBeNull();
    }

    [Fact]
    public void Last_picked_memory_is_per_action_key()
    {
        var p = new VariantPicker(new Random(5));
        var one = new[] { new VariantDef("x") };
        p.Pick(one, "walk", null).ShouldBe("x");
        // idle has its own memory: the single candidate is still returned even though walk just picked it.
        p.Pick(one, "idle", null).ShouldBe("x");
    }

    [Fact]
    public void Pickers_are_independent_instances()
    {
        var p1 = new VariantPicker(new Random(9));
        var p2 = new VariantPicker(new Random(9));
        var a = p1.Pick(AB, "k", null);
        p1.Pick(AB, "k", null);
        // p2 has no memory of p1's picks: its first pick equals p1's first pick.
        p2.Pick(AB, "k", null).ShouldBe(a);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Non_positive_weight_is_treated_as_one(int w)
    {
        var p = new VariantPicker(new Random(2));
        var c = new[] { new VariantDef("A", "neutral", w), new VariantDef("B", "neutral", w) };
        var seen = new HashSet<string>();
        for (int i = 0; i < 20; i++) seen.Add(p.Pick(c, "k", null)!);
        seen.ShouldBe(new[] { "A", "B" }, ignoreOrder: true);
    }

    [Fact]
    public void Huge_weights_do_not_throw_or_overflow()
    {
        var p = new VariantPicker(new Random(2));
        var c = new[] { new VariantDef("A", "neutral", int.MaxValue), new VariantDef("B", "neutral", int.MaxValue), new VariantDef("C", "neutral", int.MaxValue) };
        for (int i = 0; i < 50; i++) p.Pick(c, "k", null).ShouldNotBeNull();
    }
}

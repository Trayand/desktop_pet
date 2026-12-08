using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class FrameBudgetTests
{
    [Fact]
    public void TryAdd_UnderBudget_Succeeds_AndCountsBytes()
    {
        var b = new FrameBudget(100);
        b.TryAdd("a", 40, false).ShouldBeTrue();
        b.TryAdd("b", 30, false).ShouldBeTrue();
        b.ResidentBytes.ShouldBe(70);
        b.EvictFor(30).ShouldBeEmpty();
    }

    [Fact]
    public void EvictFor_ReturnsLeastRecentlyUsedFirst_UntilIncomingFits()
    {
        var b = new FrameBudget(100);
        b.TryAdd("a", 40, false);
        b.TryAdd("b", 40, false);
        b.TryAdd("c", 20, false);
        var evicted = b.EvictFor(50);
        evicted.ShouldBe(new object[] { "a", "b" });
        b.ResidentBytes.ShouldBe(20);
    }

    [Fact]
    public void Touch_MovesKeyToMostRecent()
    {
        var b = new FrameBudget(100);
        b.TryAdd("a", 40, false);
        b.TryAdd("b", 40, false);
        b.Touch("a");
        b.EvictFor(40).ShouldBe(new object[] { "b" });
        b.Contains("a").ShouldBeTrue();
    }

    [Fact]
    public void Pinned_AreNeverEvicted_EvenWhenOldest()
    {
        var b = new FrameBudget(100);
        b.TryAdd("pin", 60, true);
        b.TryAdd("x", 30, false);
        b.EvictFor(50).ShouldBe(new object[] { "x" });
        b.Contains("pin").ShouldBeTrue();
    }

    [Fact]
    public void OnlyPinnedLeft_IncomingStillAdmitted_ResidentMayExceedBudget()
    {
        var b = new FrameBudget(100);
        b.TryAdd("pin", 90, true);
        b.EvictFor(50).ShouldBeEmpty();
        b.TryAdd("new", 50, false).ShouldBeTrue();
        b.ResidentBytes.ShouldBe(140);
    }

    [Fact]
    public void SharedPayload_CountsOnce_AndFreesWhenLastOwnerRemoved()
    {
        var b = new FrameBudget(1000);
        var shared = new object();
        b.TryAdd("s1", [(shared, 100L)], false);
        b.TryAdd("s2", [(shared, 100L), (new object(), 50L)], false);
        b.ResidentBytes.ShouldBe(150);
        b.Remove("s1");
        b.ResidentBytes.ShouldBe(150);
        b.IsPayloadResident(shared).ShouldBeTrue();
        b.Remove("s2");
        b.ResidentBytes.ShouldBe(0);
        b.IsPayloadResident(shared).ShouldBeFalse();
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    public void NonPositiveBytes_AreRejected(long bytes)
    {
        var b = new FrameBudget(100);
        Should.Throw<ArgumentOutOfRangeException>(() => b.TryAdd("a", bytes, false));
        b.ResidentBytes.ShouldBe(0);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void BudgetBelowOne_IsRejected(long budget) =>
        Should.Throw<ArgumentOutOfRangeException>(() => new FrameBudget(budget));

    [Fact]
    public void DuplicateKey_ReturnsFalse_AndDoesNotDoubleCount()
    {
        var b = new FrameBudget(100);
        b.TryAdd("a", 10, false).ShouldBeTrue();
        b.TryAdd("a", 10, false).ShouldBeFalse();
        b.ResidentBytes.ShouldBe(10);
    }

    [Fact]
    public void SetPinned_ProtectsAnExistingEntry()
    {
        var b = new FrameBudget(100);
        b.TryAdd("a", 60, false);
        b.SetPinned("a", true);
        b.EvictFor(60).ShouldBeEmpty();
        b.SetPinned("a", false);
        b.EvictFor(60).ShouldBe(new object[] { "a" });
    }

    [Fact]
    public void RandomOperations_NeverGoNegative_AndMatchRecount()
    {
        var rng = new Random(20260507);
        var b = new FrameBudget(500);
        var live = new Dictionary<string, int>();
        var payloads = Enumerable.Range(0, 12).Select(_ => new object()).ToArray();
        var sizes = Enumerable.Range(0, 12).Select(i => 10L + i * 7).ToArray();
        for (var i = 0; i < 2000; i++)
        {
            var key = "k" + rng.Next(40);
            switch (rng.Next(4))
            {
                case 0:
                    var p = rng.Next(payloads.Length);
                    if (b.TryAdd(key, [(payloads[p], sizes[p])], rng.Next(8) == 0)) live[key] = p;
                    break;
                case 1:
                    b.Touch(key);
                    break;
                case 2:
                    b.Remove(key);
                    live.Remove(key);
                    break;
                default:
                    foreach (var k in b.EvictFor(rng.Next(1, 200))) live.Remove((string)k);
                    break;
            }
            b.ResidentBytes.ShouldBeGreaterThanOrEqualTo(0);
            var expected = live.Values.Distinct().Sum(pi => sizes[pi]);
            b.ResidentBytes.ShouldBe(expected);
        }
    }
}

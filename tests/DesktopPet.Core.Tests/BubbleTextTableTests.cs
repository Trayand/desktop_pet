using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class BubbleTextTableTests
{
    [Fact]
    public void Every_key_has_safe_ascii_text()
    {
        foreach (var k in Enum.GetValues<BubbleKey>())
        {
            var t = BubbleTextTable.Text(k);
            // Phase 10 plan 10-07 (D-25): cap deliberately raised 16 -> 21 for the three reaction bubbles.
            t.Length.ShouldBeInRange(1, 21);
            t.ShouldAllBe(c => c >= 0x20 && c <= 0x7E);
            t.ShouldNotContain("{");
            t.ShouldNotContain("}");
        }
    }

    [Fact]
    public void Expected_keys_and_text()
    {
        var names = Enum.GetNames<BubbleKey>();
        foreach (var n in new[] { "Hi", "Bye", "Stay", "Hungry", "Yum", "Sleepy", "WelcomeBack", "GoodMorning", "GoodNight", "LowBattery" }) names.ShouldContain(n);
        BubbleTextTable.Text(BubbleKey.Bye).ShouldBe("Bye!");
        BubbleTextTable.Text(BubbleKey.Stay).ShouldBe("Stay");
    }

    [Fact]
    public void Texts_are_pinned_by_literals()
    {
        BubbleTextTable.Text(BubbleKey.Hi).ShouldBe("Hi!");
        BubbleTextTable.Text(BubbleKey.Bye).ShouldBe("Bye!");
        BubbleTextTable.Text(BubbleKey.Stay).ShouldBe("Stay");
        BubbleTextTable.Text(BubbleKey.Hungry).ShouldBe("I'm hungry");
        BubbleTextTable.Text(BubbleKey.Yum).ShouldBe("Yum!");
        BubbleTextTable.Text(BubbleKey.Sleepy).ShouldBe("So sleepy");
        BubbleTextTable.Text(BubbleKey.WelcomeBack).ShouldBe("Welcome back");
        BubbleTextTable.Text(BubbleKey.GoodMorning).ShouldBe("Good morning!");
        BubbleTextTable.Text(BubbleKey.GoodNight).ShouldBe("It's getting late");
        BubbleTextTable.Text(BubbleKey.LowBattery).ShouldBe("Low battery, plug in?");
    }

    [Fact]
    public void Old_seven_texts_stay_within_16_and_new_three_within_21()
    {
        foreach (var k in new[] { BubbleKey.Hi, BubbleKey.Bye, BubbleKey.Stay, BubbleKey.Hungry, BubbleKey.Yum, BubbleKey.Sleepy, BubbleKey.WelcomeBack })
            BubbleTextTable.Text(k).Length.ShouldBeLessThanOrEqualTo(16);
        foreach (var k in new[] { BubbleKey.GoodMorning, BubbleKey.GoodNight, BubbleKey.LowBattery })
            BubbleTextTable.Text(k).Length.ShouldBeLessThanOrEqualTo(21);
    }
}

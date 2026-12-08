using DesktopPet.Core.Expression;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>D-02 noise test: needs wobbling +/-2 around every threshold must not flicker the emotion.</summary>
public class EmotionNoiseTests
{
    [Theory]
    [InlineData(35.0, 80.0, 80.0)] // around Sleepy enter
    [InlineData(45.0, 80.0, 80.0)] // around Sleepy exit
    [InlineData(80.0, 30.0, 80.0)] // around Sad enter
    [InlineData(80.0, 40.0, 80.0)] // around Sad exit
    [InlineData(80.0, 80.0, 25.0)] // around Grumpy(hunger) enter
    [InlineData(80.0, 80.0, 35.0)] // around Grumpy(hunger) exit
    public void Single_threshold_wobble_changes_at_most_once_per_60s(double energyCenter, double happinessCenter, double hungerCenter)
    {
        // Each case wobbles the need under test; the other two stay healthy. The 'center' triples are (energy, happiness, hunger).
        Run(energyCenter, happinessCenter, hungerCenter);
    }

    [Fact]
    public void All_three_needs_wobbling_at_once_changes_at_most_once_per_60s()
    {
        Run(35, 30, 25);
        Run(45, 40, 35);
    }

    private static void Run(double energy, double happiness, double hunger)
    {
        var pattern = new[] { -2.0, +2.0, -2.0, -2.0, +2.0, +2.0, -2.0, +2.0 };
        var m = new EmotionModel();
        var changes = new List<int>();
        var last = Emotion.Neutral;
        for (var s = 0; s < 600; s++)
        {
            var w = pattern[s % pattern.Length];
            var w2 = pattern[(s + 3) % pattern.Length];
            var w3 = pattern[(s + 5) % pattern.Length];
            var inputs = EmotionModelTests.In(
                hunger: Math.Abs(hunger - 80) < 1e-9 ? 80 : hunger + w3,
                energy: Math.Abs(energy - 80) < 1e-9 ? 80 : energy + w,
                happiness: Math.Abs(happiness - 80) < 1e-9 ? 80 : happiness + w2);
            m.Step(inputs, TimeSpan.FromSeconds(s));
            if (m.Current != last) { changes.Add(s); last = m.Current; }
        }
        for (var start = 0; start < 600; start += 1)
            changes.Count(c => c >= start && c < start + 60).ShouldBeLessThanOrEqualTo(1,
                $"more than one emotion change in the 60 s window starting at {start}s (changes at {string.Join(",", changes)})");
    }
}

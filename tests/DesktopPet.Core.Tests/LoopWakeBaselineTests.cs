using Xunit;
using DesktopPet.Core.Tests.Support;
using Shouldly;

namespace DesktopPet.Core.Tests;

/// <summary>Phase 8 resting wake-count baseline captured from the unmodified agent and LoopPlanner (plan 09-07 Task 1).</summary>
public class LoopWakeBaselineTests
{
    // Captured once against the unmodified Phase 8 code; see RestingWakeScenario for the constants.
    internal const int Phase8RestingWakes = 3285;

    [Fact]
    public void Phase8_resting_wake_count()
    {
        var first = RestingWakeScenario.CountWakes();
        RestingWakeScenario.CountWakes().ShouldBe(first);
        first.ShouldBe(Phase8RestingWakes);
    }
}

using DesktopPet.Core.Update;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class UpdateCadenceTests
{
    [Fact] public void Startup_delay_is_two_minutes() => UpdateCadence.StartupDelay.ShouldBe(TimeSpan.FromMinutes(2));
    [Fact] public void Interval_is_six_hours() => UpdateCadence.Interval.ShouldBe(TimeSpan.FromHours(6));

    [Theory]
    [InlineData(1, 15)]
    [InlineData(2, 60)]
    [InlineData(3, 360)]
    [InlineData(10, 360)]
    public void Backoff_steps(int failures, int minutes) =>
        UpdateCadence.BackoffAfterFailure(failures).ShouldBe(TimeSpan.FromMinutes(minutes));

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Non_positive_failures_use_the_interval(int failures) =>
        UpdateCadence.BackoffAfterFailure(failures).ShouldBe(UpdateCadence.Interval);
}

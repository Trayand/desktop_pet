using DesktopPet.Core.Shell;
using DesktopPet.Core.Tests.Fakes;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class IconPlayCadenceTests
{
    private static (IconPlayCadence c, FakePrankClock k) Make()
    {
        var k = new FakePrankClock();
        return (new IconPlayCadence(k), k);
    }

    [Fact]
    public void NotDue_DuringStartGrace()
    {
        var (c, k) = Make();
        c.NoteAppStart();
        k.Advance(TimeSpan.FromSeconds(59));
        c.IsDue().ShouldBeFalse();
        c.UntilNext().ShouldBe(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Due_AfterStartGrace_WhenNeverStarted()
    {
        var (c, k) = Make();
        k.Advance(TimeSpan.FromSeconds(60));
        c.IsDue().ShouldBeTrue();
        c.UntilNext().ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void Normal_TenMinutesAfterStart()
    {
        var (c, k) = Make();
        k.Advance(TimeSpan.FromMinutes(2));
        c.NoteStarted();
        k.Advance(TimeSpan.FromMinutes(9.9));
        c.IsDue().ShouldBeFalse();
        k.Advance(TimeSpan.FromMinutes(0.1));
        c.IsDue().ShouldBeTrue();
    }

    [Fact]
    public void Calm_TwentyMinutes()
    {
        var (c, k) = Make();
        c.SetActivity(ActivityLevel.Calm);
        k.Advance(TimeSpan.FromMinutes(1));
        c.NoteStarted();
        k.Advance(TimeSpan.FromMinutes(19));
        c.IsDue().ShouldBeFalse();
        k.Advance(TimeSpan.FromMinutes(1));
        c.IsDue().ShouldBeTrue();
    }

    [Fact]
    public void Chaotic_FiveMinutes_Floor()
    {
        var (c, k) = Make();
        c.SetActivity(ActivityLevel.Chaotic);
        k.Advance(TimeSpan.FromMinutes(1));
        c.NoteStarted();
        k.Advance(TimeSpan.FromMinutes(4.9));
        c.IsDue().ShouldBeFalse();
        k.Advance(TimeSpan.FromMinutes(0.1));
        c.IsDue().ShouldBeTrue();
        IconPlayCadence.IntervalFor(ActivityLevel.Chaotic).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void ActivityChange_RederivesFromLastStart()
    {
        var (c, k) = Make();
        k.Advance(TimeSpan.FromMinutes(1));
        c.NoteStarted();
        k.Advance(TimeSpan.FromMinutes(6));
        c.IsDue().ShouldBeFalse();
        c.SetActivity(ActivityLevel.Chaotic);
        c.IsDue().ShouldBeTrue();
        c.SetActivity(ActivityLevel.Calm);
        c.IsDue().ShouldBeFalse();
        c.UntilNext().ShouldBe(TimeSpan.FromMinutes(14));
    }

    [Fact]
    public void Resume_RestartsGrace()
    {
        var (c, k) = Make();
        k.Advance(TimeSpan.FromMinutes(30));
        c.IsDue().ShouldBeTrue();
        c.NoteResume();
        c.IsDue().ShouldBeFalse();
        k.Advance(TimeSpan.FromSeconds(60));
        c.IsDue().ShouldBeTrue();
    }

    [Fact]
    public void Resume_DoesNotMakeIntervalDueEarlier()
    {
        var (c, k) = Make();
        k.Advance(TimeSpan.FromMinutes(1));
        c.NoteStarted();
        k.Advance(TimeSpan.FromMinutes(5));
        c.NoteResume();
        k.Advance(TimeSpan.FromMinutes(2));
        c.IsDue().ShouldBeFalse();
        c.UntilNext().ShouldBe(TimeSpan.FromMinutes(3));
    }

    [Fact]
    public void UntilNext_NeverNegative()
    {
        var (c, k) = Make();
        k.Advance(TimeSpan.FromHours(5));
        c.UntilNext().ShouldBe(TimeSpan.Zero);
    }
}

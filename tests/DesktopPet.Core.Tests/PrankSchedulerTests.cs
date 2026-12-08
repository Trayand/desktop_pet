using DesktopPet.Core.Prank;
using DesktopPet.Core.Tests.Fakes;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PrankSchedulerTests
{
    private static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);

    private static (PrankScheduler s, FakePrankClock c) Make(int seed = 1, ActivityLevel lvl = ActivityLevel.Normal)
    {
        var c = new FakePrankClock();
        var s = new PrankScheduler(c, new Random(seed));
        s.SetActivity(lvl);
        return (s, c);
    }

    [Fact]
    public void Constants_match_decisions()
    {
        PrankScheduler.ReturnDelay.ShouldBe(Min(2));
        PrankScheduler.IconStartGrace.ShouldBe(Min(10));
        PrankScheduler.HardFloorIcons.ShouldBe(Min(8));
    }

    [Fact]
    public void Icons_not_due_in_first_ten_minutes_after_app_start()
    {
        var (s, c) = Make();
        s.NoteAppStart();
        c.Advance(Min(9.99));
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
        s.TryClaim(PrankKind.Icons).ShouldBeFalse();
        c.Advance(Min(0.01));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
        s.TryClaim(PrankKind.Icons).ShouldBeTrue();
    }

    [Fact]
    public void Resume_gives_a_fresh_ten_minute_icon_grace()
    {
        var (s, c) = Make();
        s.NoteAppStart();
        c.Advance(Min(60));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
        s.NoteResume();
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
        c.Advance(Min(9.9));
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
        c.Advance(Min(0.1));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
    }

    [Fact]
    public void Grace_applies_to_icons_only()
    {
        var (s, _) = Make();
        s.NoteAppStart();
        s.IsDue(PrankKind.Cursor).ShouldBeTrue();
        s.IsDue(PrankKind.Windows).ShouldBeTrue();
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
    }

    [Fact]
    public void Failed_claim_does_not_change_state()
    {
        var (s, c) = Make();
        s.NoteAppStart();
        s.TryClaim(PrankKind.Icons).ShouldBeFalse();
        c.Advance(Min(10));
        s.TryClaim(PrankKind.Icons).ShouldBeTrue();
    }

    [Fact]
    public void Normal_icons_not_due_before_fifteen_minutes_after_claim()
    {
        var (s, c) = Make();
        s.TryClaim(PrankKind.Icons).ShouldBeTrue();
        c.Advance(Min(14.99));
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
        c.Advance(Min(1.6));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
    }

    [Theory]
    [InlineData(PrankKind.Cursor, 30)]
    [InlineData(PrankKind.Windows, 20)]
    public void Normal_cursor_and_windows_cadence(PrankKind k, double minutes)
    {
        var (s, c) = Make();
        s.TryClaim(k).ShouldBeTrue();
        c.Advance(Min(minutes - 0.01));
        s.IsDue(k).ShouldBeFalse();
        c.Advance(Min(minutes * 0.10 + 0.02));
        s.IsDue(k).ShouldBeTrue();
    }

    [Fact]
    public void Calm_doubles_and_chaotic_uses_floors()
    {
        foreach (var (lvl, i, cu, w) in new[]
                 {
                     (ActivityLevel.Calm, 30.0, 60.0, 40.0),
                     (ActivityLevel.Chaotic, 8.0, 15.0, 10.0),
                 })
        {
            var (s, c) = Make(7, lvl);
            s.TryClaim(PrankKind.Icons);
            s.TryClaim(PrankKind.Cursor);
            s.TryClaim(PrankKind.Windows);
            s.IntervalFor(PrankKind.Icons).ShouldBeGreaterThanOrEqualTo(Min(i));
            s.IntervalFor(PrankKind.Icons).ShouldBeLessThanOrEqualTo(Min(i * 1.1));
            s.IntervalFor(PrankKind.Cursor).ShouldBeGreaterThanOrEqualTo(Min(cu));
            s.IntervalFor(PrankKind.Windows).ShouldBeGreaterThanOrEqualTo(Min(w));
            c.Advance(Min(i - 0.01));
            s.IsDue(PrankKind.Icons).ShouldBeFalse();
        }
    }

    [Fact]
    public void Jitter_is_one_sided_across_500_seeds_for_every_level_and_kind()
    {
        var bases = new Dictionary<ActivityLevel, double[]>
        {
            [ActivityLevel.Normal] = new[] { 15.0, 30.0, 20.0 },
            [ActivityLevel.Calm] = new[] { 30.0, 60.0, 40.0 },
            [ActivityLevel.Chaotic] = new[] { 8.0, 15.0, 10.0 },
        };

        for (var seed = 0; seed < 500; seed++)
        {
            foreach (var (lvl, b) in bases)
            {
                foreach (var kind in new[] { PrankKind.Icons, PrankKind.Cursor, PrankKind.Windows })
                {
                    var (s, c) = Make(seed, lvl);
                    var baseM = b[(int)kind];
                    s.TryClaim(kind).ShouldBeTrue();
                    for (var n = 0; n < 4; n++)
                    {
                        var iv = s.IntervalFor(kind);
                        iv.ShouldBeGreaterThanOrEqualTo(Min(baseM));
                        iv.ShouldBeLessThanOrEqualTo(Min(baseM * 1.10) + TimeSpan.FromTicks(1));
                        s.UntilNext(new[] { kind })!.Value.ShouldBe(iv);
                        c.Advance(iv - TimeSpan.FromTicks(1));
                        s.IsDue(kind).ShouldBeFalse();
                        c.Advance(TimeSpan.FromTicks(1));
                        s.TryClaim(kind).ShouldBeTrue();
                    }
                }
            }
        }
    }

    [Fact]
    public void Seeded_scheduler_is_deterministic()
    {
        var (a, _) = Make(42);
        var (b, _) = Make(42);
        a.TryClaim(PrankKind.Icons);
        b.TryClaim(PrankKind.Icons);
        a.IntervalFor(PrankKind.Icons).ShouldBe(b.IntervalFor(PrankKind.Icons));
    }

    [Fact]
    public void Never_run_kind_is_due_after_grace()
    {
        var (s, c) = Make();
        s.IsDue(PrankKind.Cursor).ShouldBeTrue();
        s.IsDue(PrankKind.Icons).ShouldBeTrue(); // no NoteAppStart yet: no grace recorded
        s.NoteAppStart();
        s.UntilNext(new[] { PrankKind.Icons })!.Value.ShouldBe(Min(10));
        c.Advance(Min(10));
        s.UntilNext(new[] { PrankKind.Icons })!.Value.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void UntilNext_is_minimum_across_enabled_and_null_when_none()
    {
        var (s, _) = Make();
        s.TryClaim(PrankKind.Icons);
        s.TryClaim(PrankKind.Cursor);
        s.TryClaim(PrankKind.Windows);
        var min = s.UntilNext(new[] { PrankKind.Icons, PrankKind.Cursor, PrankKind.Windows })!.Value;
        min.ShouldBe(s.IntervalFor(PrankKind.Icons));
        s.UntilNext(new[] { PrankKind.Cursor, PrankKind.Windows })!.Value.ShouldBe(s.IntervalFor(PrankKind.Windows));
        s.UntilNext(Array.Empty<PrankKind>()).ShouldBeNull();
    }

    [Fact]
    public void SetActivity_rederives_from_last_claim()
    {
        var (s, c) = Make(3);
        s.TryClaim(PrankKind.Icons);
        c.Advance(Min(20));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
        s.SetActivity(ActivityLevel.Calm);
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
        c.Advance(Min(15));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
        s.SetActivity(ActivityLevel.Chaotic);
        s.IntervalFor(PrankKind.Icons).ShouldBeGreaterThanOrEqualTo(Min(8));
    }

    [Fact]
    public void Write_throttle_allows_one_per_second()
    {
        var (s, c) = Make();
        s.TryReserveWrite().ShouldBeTrue();
        s.TryReserveWrite().ShouldBeFalse();
        c.Advance(TimeSpan.FromMilliseconds(999));
        s.TryReserveWrite().ShouldBeFalse();
        c.Advance(TimeSpan.FromMilliseconds(1));
        s.TryReserveWrite().ShouldBeTrue();
    }

    [Fact]
    public void Kinds_are_independent()
    {
        var (s, _) = Make();
        s.TryClaim(PrankKind.Cursor);
        s.IsDue(PrankKind.Cursor).ShouldBeFalse();
        s.IsDue(PrankKind.Windows).ShouldBeTrue();
    }
}

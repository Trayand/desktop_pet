using DesktopPet.Core.Prank;
using DesktopPet.Core.Tests.Fakes;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Cadence after the 2026-12-11 owner report ("turned every prank on, nothing happened in 10 minutes"): a short warm-up
/// (Calm 3 min / Normal 90 s / Chaotic 45 s) after start, Resume or switching a kind on; per-kind intervals Normal
/// 8 / 10 / 6 min, Calm x2, Chaotic floors 4 / 5 / 3; and a breather of the warm-up length between any two pranks.
/// </summary>
public class PrankSchedulerTests
{
    private static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);
    private static TimeSpan Sec(double s) => TimeSpan.FromSeconds(s);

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
        PrankScheduler.HardFloorIcons.ShouldBe(Min(4));
        PrankScheduler.HardFloorCursor.ShouldBe(Min(5));
        PrankScheduler.HardFloorWindows.ShouldBe(Min(3));
        PrankScheduler.WarmUp(ActivityLevel.Calm).ShouldBe(Min(3));
        PrankScheduler.WarmUp(ActivityLevel.Normal).ShouldBe(Sec(90));
        PrankScheduler.WarmUp(ActivityLevel.Chaotic).ShouldBe(Sec(45));
        foreach (var l in new[] { ActivityLevel.Calm, ActivityLevel.Normal, ActivityLevel.Chaotic })
            PrankScheduler.Breather(l).ShouldBe(PrankScheduler.WarmUp(l));
    }

    [Theory]
    [InlineData(ActivityLevel.Calm, 180)]
    [InlineData(ActivityLevel.Normal, 90)]
    [InlineData(ActivityLevel.Chaotic, 45)]
    public void Icons_are_due_right_after_the_warm_up_from_app_start(ActivityLevel lvl, double seconds)
    {
        var (s, c) = Make(1, lvl);
        s.NoteAppStart();
        s.IsDue(PrankKind.Cursor).ShouldBeTrue(); // D-01: the start warm-up is for icons only
        s.IsDue(PrankKind.Windows).ShouldBeTrue();
        c.Advance(Sec(seconds) - TimeSpan.FromTicks(1));
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
        s.InWarmUp(PrankKind.Icons).ShouldBeTrue();
        s.TryClaim(PrankKind.Icons).ShouldBeFalse();
        c.Advance(TimeSpan.FromTicks(1));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
        s.InWarmUp(PrankKind.Icons).ShouldBeFalse();
        s.TryClaim(PrankKind.Icons).ShouldBeTrue();
    }

    [Theory]
    [InlineData(ActivityLevel.Calm, 180)]
    [InlineData(ActivityLevel.Normal, 90)]
    [InlineData(ActivityLevel.Chaotic, 45)]
    public void Every_kind_is_due_right_after_the_warm_up_from_switching_on(ActivityLevel lvl, double seconds)
    {
        foreach (var k in new[] { PrankKind.Icons, PrankKind.Cursor, PrankKind.Windows })
        {
            var (s, c) = Make(1, lvl);
            s.NoteEnabled(k);
            c.Advance(Sec(seconds) - TimeSpan.FromTicks(1));
            s.IsDue(k).ShouldBeFalse();
            s.InWarmUp(k).ShouldBeTrue();
            s.TryClaim(k).ShouldBeFalse();
            c.Advance(TimeSpan.FromTicks(1));
            s.IsDue(k).ShouldBeTrue();
            s.TryClaim(k).ShouldBeTrue();
        }
    }

    [Fact]
    public void First_prank_comes_within_three_minutes_of_switching_on_at_every_level()
    {
        foreach (var lvl in new[] { ActivityLevel.Calm, ActivityLevel.Normal, ActivityLevel.Chaotic })
        {
            var (s, _) = Make(1, lvl);
            s.NoteAppStart();
            foreach (var k in new[] { PrankKind.Icons, PrankKind.Cursor, PrankKind.Windows }) s.NoteEnabled(k);
            s.UntilNext(new[] { PrankKind.Icons, PrankKind.Cursor, PrankKind.Windows })!.Value.ShouldBeLessThanOrEqualTo(Min(3));
        }
    }

    [Fact]
    public void Resume_gives_a_fresh_icon_warm_up()
    {
        var (s, c) = Make();
        s.NoteAppStart();
        c.Advance(Min(60));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
        s.NoteResume();
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
        s.IsDue(PrankKind.Cursor).ShouldBeTrue();
        c.Advance(Sec(89.9));
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
        c.Advance(Sec(0.1));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
    }

    [Fact]
    public void Switching_a_kind_on_gives_that_kind_its_own_warm_up()
    {
        var (s, c) = Make();
        s.NoteAppStart();
        c.Advance(Min(30));
        s.IsDue(PrankKind.Cursor).ShouldBeTrue();
        s.NoteEnabled(PrankKind.Cursor);
        s.IsDue(PrankKind.Cursor).ShouldBeFalse(); // never fires while the Settings window is still in front
        s.IsDue(PrankKind.Windows).ShouldBeTrue(); // other kinds unaffected
        c.Advance(Sec(90));
        s.IsDue(PrankKind.Cursor).ShouldBeTrue();
    }

    [Fact]
    public void Failed_claim_does_not_change_state()
    {
        var (s, c) = Make();
        s.NoteAppStart();
        s.TryClaim(PrankKind.Icons).ShouldBeFalse();
        c.Advance(Sec(90));
        s.TryClaim(PrankKind.Icons).ShouldBeTrue();
    }

    [Theory]
    [InlineData(PrankKind.Icons, 8)]
    [InlineData(PrankKind.Cursor, 10)]
    [InlineData(PrankKind.Windows, 6)]
    public void Normal_cadence_per_kind(PrankKind k, double minutes)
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
                     (ActivityLevel.Calm, 16.0, 20.0, 12.0),
                     (ActivityLevel.Chaotic, 4.0, 5.0, 3.0),
                 })
        {
            var (s, c) = Make(7, lvl);
            s.TryClaim(PrankKind.Icons);
            c.Advance(Min(5)); // past the breather so the next claims succeed
            s.TryClaim(PrankKind.Cursor);
            c.Advance(Min(5));
            s.TryClaim(PrankKind.Windows);
            s.IntervalFor(PrankKind.Icons).ShouldBeGreaterThanOrEqualTo(Min(i));
            s.IntervalFor(PrankKind.Icons).ShouldBeLessThanOrEqualTo(Min(i * 1.1));
            s.IntervalFor(PrankKind.Cursor).ShouldBeGreaterThanOrEqualTo(Min(cu));
            s.IntervalFor(PrankKind.Windows).ShouldBeGreaterThanOrEqualTo(Min(w));
        }
    }

    [Fact]
    public void Breather_keeps_two_kinds_from_firing_back_to_back()
    {
        foreach (var lvl in new[] { ActivityLevel.Calm, ActivityLevel.Normal, ActivityLevel.Chaotic })
        {
            var (s, c) = Make(1, lvl);
            s.TryClaim(PrankKind.Windows).ShouldBeTrue();
            s.IsDue(PrankKind.Cursor).ShouldBeFalse();
            s.IsDue(PrankKind.Icons).ShouldBeFalse();
            c.Advance(PrankScheduler.Breather(lvl) - TimeSpan.FromTicks(1));
            s.IsDue(PrankKind.Cursor).ShouldBeFalse();
            c.Advance(TimeSpan.FromTicks(1));
            s.IsDue(PrankKind.Cursor).ShouldBeTrue();
            s.IsDue(PrankKind.Windows).ShouldBeFalse(); // its own interval is longer than the breather
        }
    }

    [Fact]
    public void Jitter_is_one_sided_across_500_seeds_for_every_level_and_kind()
    {
        var bases = new Dictionary<ActivityLevel, double[]>
        {
            [ActivityLevel.Normal] = new[] { 8.0, 10.0, 6.0 },
            [ActivityLevel.Calm] = new[] { 16.0, 20.0, 12.0 },
            [ActivityLevel.Chaotic] = new[] { 4.0, 5.0, 3.0 },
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
    public void Never_run_kind_is_due_after_warm_up()
    {
        var (s, c) = Make();
        s.IsDue(PrankKind.Cursor).ShouldBeTrue(); // no NoteAppStart yet: no warm-up recorded
        s.NoteAppStart();
        s.UntilNext(new[] { PrankKind.Icons })!.Value.ShouldBe(Sec(90));
        s.UntilDue(PrankKind.Icons).ShouldBe(Sec(90));
        c.Advance(Sec(90));
        s.UntilNext(new[] { PrankKind.Icons })!.Value.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void UntilNext_is_minimum_across_enabled_and_null_when_none()
    {
        var (s, c) = Make();
        s.TryClaim(PrankKind.Icons);
        c.Advance(Min(2));
        s.TryClaim(PrankKind.Cursor).ShouldBeTrue();
        // Windows never ran: due once the breather after the cursor claim has passed.
        s.UntilNext(new[] { PrankKind.Icons, PrankKind.Cursor, PrankKind.Windows })!.Value.ShouldBe(Sec(90));
        s.UntilNext(new[] { PrankKind.Icons, PrankKind.Cursor })!.Value
            .ShouldBe(s.IntervalFor(PrankKind.Icons) - Min(2));
        s.UntilNext(Array.Empty<PrankKind>()).ShouldBeNull();
    }

    [Fact]
    public void SetActivity_rederives_from_last_claim()
    {
        var (s, c) = Make(3);
        s.TryClaim(PrankKind.Icons);
        c.Advance(Min(10));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
        s.SetActivity(ActivityLevel.Calm);
        s.IsDue(PrankKind.Icons).ShouldBeFalse();
        c.Advance(Min(8));
        s.IsDue(PrankKind.Icons).ShouldBeTrue();
        s.SetActivity(ActivityLevel.Chaotic);
        s.IntervalFor(PrankKind.Icons).ShouldBeGreaterThanOrEqualTo(Min(4));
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
    public void Kinds_have_independent_intervals()
    {
        var (s, c) = Make();
        s.TryClaim(PrankKind.Cursor);
        c.Advance(Min(2));
        s.IsDue(PrankKind.Cursor).ShouldBeFalse();
        s.IsDue(PrankKind.Windows).ShouldBeTrue();
    }
}

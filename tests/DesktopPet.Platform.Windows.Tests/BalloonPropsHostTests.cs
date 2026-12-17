using System.Diagnostics;
using DesktopPet.Core;
using DesktopPet.Core.Persistence;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>ADR 0015: the floating balloon house in PropsHost (real windows on a synthetic monitor far off screen).</summary>
public class BalloonPropsHostTests
{
    private const int OX = -20000, OY = -20000;

    private static IReadOnlyList<MonitorInfo> One() =>
        [new MonitorInfo(0, new PxRect(OX, OY, OX + 1920, OY + 1080), new PxRect(OX, OY, OX + 1920, OY + 1040), 96, true)];

    private static int Floor => OY + 1040;

    private static PropsHost Make(bool balloons, out IReadOnlyList<MonitorInfo> m)
    {
        m = One();
        var h = new PropsHost();
        h.SetBalloons(balloons);
        var s = new PetStateFile(2, null, null) with { HouseX = OX + 400, HouseY = Floor, BowlX = OX + 1500, BowlY = Floor };
        h.Initialize(s, WorldGeometry.FromMonitors(m), m, OX + 960, Floor);
        return h;
    }

    private static void RunWhileAnimating(PropsHost h, int maxMs = 4000)
    {
        var sw = Stopwatch.StartNew();
        while (h.IsAnimating && sw.ElapsedMilliseconds < maxMs)
        {
            h.Step();
            Thread.Sleep(5);
        }
        h.IsAnimating.ShouldBeFalse();
    }

    private static PropsHost Floating(out IReadOnlyList<MonitorInfo> m)
    {
        var h = Make(true, out m);
        h.Step(); // lifts at the first step
        h.BalloonPhase.ShouldBe(BalloonPhase.Lifting);
        h.IsAnimating.ShouldBeTrue();
        RunWhileAnimating(h);
        h.BalloonPhase.ShouldBe(BalloonPhase.Floating);
        return h;
    }

    [Fact]
    public void Off_by_default_the_house_is_a_plain_house()
    {
        using var h = Make(false, out _);
        h.BalloonsOn.ShouldBeFalse();
        h.Step();
        h.BalloonPhase.ShouldBe(BalloonPhase.Off);
        h.IsAnimating.ShouldBeFalse();
        h.WindowOf(PropKind.House).IsVisible.ShouldBeTrue();
    }

    [Fact]
    public void It_lifts_off_and_rests_in_the_air_while_the_pets_target_stays_on_the_ground()
    {
        using var h = Floating(out _);
        h.IsAnimating.ShouldBeFalse(); // resting: no frames
        h.Step();
        h.IsAnimating.ShouldBeFalse();
        h.HomeTarget!.Value.FeetY.ShouldBe(Floor);
        h.WriteTo(new PetStateFile(2, null, null)).HouseY.ShouldBe(Floor);
    }

    [Fact]
    public void A_pet_coming_close_pops_it_and_it_falls_to_the_floor()
    {
        using var h = Floating(out _);
        int pops = 0, changed = 0;
        h.BalloonsPopped += () => pops++;
        h.Changed += () => changed++;
        var home = h.HomeTarget!.Value;
        h.NotePets([new BalloonPet(home.Cx + 30, Floor - 40, AlongGround: true)]);
        h.Step();
        pops.ShouldBe(1);
        h.BalloonPhase.ShouldBe(BalloonPhase.Popped);
        h.IsAnimating.ShouldBeTrue();
        RunWhileAnimating(h);
        h.BalloonPhase.ShouldBe(BalloonPhase.Regrowing);
        h.BalloonCount.ShouldBe(0);
        h.HomeTarget!.Value.FeetY.ShouldBe(Floor);
        changed.ShouldBe(1);
        pops.ShouldBe(1);
    }

    [Fact]
    public void A_pet_on_another_monitor_does_not_pop_it()
    {
        using var h = Floating(out _);
        var pops = 0;
        h.BalloonsPopped += () => pops++;
        h.NotePets([new BalloonPet(h.HomeTarget!.Value.Cx, OY + 3000, AlongGround: true)]);
        h.Step();
        pops.ShouldBe(0);
        h.BalloonPhase.ShouldBe(BalloonPhase.Floating);
    }

    [Fact]
    public void A_pet_going_in_lands_the_house_at_once()
    {
        using var h = Floating(out _);
        var pops = 0;
        h.BalloonsPopped += () => pops++;
        h.SetHouseOccupied(true, HouseGuest.Dog);
        pops.ShouldBe(1);
        h.BalloonPhase.ShouldBe(BalloonPhase.Regrowing);
        h.IsAnimating.ShouldBeFalse();
        h.Step();
        h.BalloonPhase.ShouldBe(BalloonPhase.Regrowing); // stays down while occupied
    }

    [Fact]
    public void Turning_the_setting_off_lands_it_without_a_pop()
    {
        using var h = Floating(out _);
        var pops = 0;
        h.BalloonsPopped += () => pops++;
        h.SetBalloons(false);
        h.BalloonPhase.ShouldBe(BalloonPhase.Off);
        RunWhileAnimating(h);
        pops.ShouldBe(0);
        h.HomeTarget!.Value.FeetY.ShouldBe(Floor);
    }

    [Fact]
    public void Concealing_mid_fall_lands_it_and_stops_frames()
    {
        using var h = Floating(out _);
        h.NotePets([new BalloonPet(h.HomeTarget!.Value.Cx, Floor - 40, AlongGround: true)]);
        h.Step();
        h.IsAnimating.ShouldBeTrue();
        h.SetConcealed(true);
        h.IsAnimating.ShouldBeFalse();
        h.BalloonPhase.ShouldBe(BalloonPhase.Regrowing);
        h.HomeTarget.ShouldBeNull(); // hidden
        h.SetConcealed(false);
        h.HomeTarget!.Value.FeetY.ShouldBe(Floor);
    }

    [Fact]
    public void Dragging_the_floating_house_drops_it_where_released_with_its_balloons()
    {
        using var h = Floating(out _);
        var home = h.HomeTarget!.Value;
        var grab = new PxPoint((int)home.Cx, Floor - 300); // the tracker keeps the grab offset; the point itself does not matter
        h.PointerDown(PropKind.House, grab);
        h.PointerMove(PropKind.House, new PxPoint(grab.X + 300, grab.Y + 20));
        h.PointerUp(PropKind.House, new PxPoint(grab.X + 300, grab.Y + 20));
        h.BalloonPhase.ShouldBe(BalloonPhase.Regrowing);
        h.BalloonCount.ShouldBe(5);
        h.HomeTarget!.Value.FeetY.ShouldBe(Floor);
        h.HomeTarget!.Value.Cx.ShouldBe(home.Cx + 300, 2);
    }
}

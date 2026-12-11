using System.Diagnostics;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Core.Persistence;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class PropsHostTests
{
    // Synthetic monitors far off any real screen so test windows never land on the visible desktop.
    private const int OX = -20000, OY = -20000;

    private static MonitorInfo Mon(int index, int left, int dpi = 96) =>
        new(index, new PxRect(OX + left, OY, OX + left + 1920, OY + 1080),
            new PxRect(OX + left, OY, OX + left + 1920, OY + 1040), dpi, index == 0);

    private static IReadOnlyList<MonitorInfo> One() => new[] { Mon(0, 0) };
    private static IReadOnlyList<MonitorInfo> Two() => new[] { Mon(0, 0), Mon(1, 1920) };

    private static PetStateFile Empty() => new(2, null, null);

    private static (double cx, double feet) Pet(IReadOnlyList<MonitorInfo> m) =>
        (m[0].WorkArea.Left + 960.0, m[0].WorkArea.Bottom);

    private static PropsHost Make(PetStateFile s, IReadOnlyList<MonitorInfo> m)
    {
        var h = new PropsHost();
        var (cx, feet) = Pet(m);
        h.Initialize(s, WorldGeometry.FromMonitors(m), m, cx, feet);
        return h;
    }

    [Fact]
    public void First_run_creates_two_visible_windows_beside_pet()
    {
        var m = One();
        using var h = Make(Empty(), m);
        h.WindowOf(PropKind.House).IsVisible.ShouldBeTrue();
        h.WindowOf(PropKind.Bowl).IsVisible.ShouldBeTrue();
        var o = h.WriteTo(Empty());
        var (cx, feet) = Pet(m);
        o.HouseX!.Value.ShouldBeLessThan((int)cx);
        o.BowlX!.Value.ShouldBeGreaterThan((int)cx);
        o.HouseY.ShouldBe((int)feet);
        o.BowlY.ShouldBe((int)feet);
    }

    [Fact]
    public void Saved_feet_centre_round_trips_exactly_twice()
    {
        var m = One();
        var floor = m[0].WorkArea.Bottom;
        var s = Empty() with { HouseX = OX + 400, HouseY = floor, BowlX = OX + 1500, BowlY = floor };
        string? Key(PetStateFile f) => $"{f.HouseX},{f.HouseY},{f.BowlX},{f.BowlY}";
        string first;
        using (var h = Make(s, m))
            first = Key(h.WriteTo(Empty()))!;
        first.ShouldBe($"{OX + 400},{floor},{OX + 1500},{floor}");
        var written = Empty() with { HouseX = OX + 400, HouseY = floor, BowlX = OX + 1500, BowlY = floor };
        using var h2 = Make(written, m);
        Key(h2.WriteTo(Empty())).ShouldBe(first);
    }

    [Fact]
    public void Coordinates_beyond_monitors_are_resnapped()
    {
        var m = One();
        var s = Empty() with { HouseX = 900000, HouseY = 900000, BowlX = -900000, BowlY = 5 };
        using var h = Make(s, m);
        var o = h.WriteTo(Empty());
        var wa = m[0].WorkArea;
        o.HouseX!.Value.ShouldBeInRange(wa.Left, wa.Right);
        o.HouseY!.Value.ShouldBeInRange(wa.Top, wa.Bottom);
        o.BowlX!.Value.ShouldBeInRange(wa.Left, wa.Right);
        o.BowlY!.Value.ShouldBeInRange(wa.Top, wa.Bottom);
    }

    [Fact]
    public void WriteTo_leaves_bowl_food_fields_untouched()
    {
        var m = One();
        using var h = Make(Empty(), m);
        h.SetBowlFull(true);
        var input = Empty() with { BowlHasFood = false, BowlFoodPlacedUtc = "2026-01-01T00:00:00Z" };
        var o = h.WriteTo(input);
        o.BowlHasFood.ShouldBeFalse();
        o.BowlFoodPlacedUtc.ShouldBe("2026-01-01T00:00:00Z");
    }

    [Fact]
    public void Food_and_home_targets_follow_flags()
    {
        var m = One();
        using var h = Make(Empty(), m);
        h.FoodTarget.ShouldBeNull();
        h.HomeTarget.ShouldNotBeNull();
        h.SetBowlFull(true);
        var f = h.FoodTarget;
        f.ShouldNotBeNull();
        f!.Value.FeetY.ShouldBe(m[0].WorkArea.Bottom);
        f.Value.SurfaceId.ShouldBeNull();
        h.SetBowlFull(false);
        h.FoodTarget.ShouldBeNull();
        h.SetHouseOccupied(true);
        h.HomeTarget.ShouldNotBeNull();
    }

    [Fact]
    public void Refresh_with_dpi_change_resizes()
    {
        var m = One();
        using var h = Make(Empty(), m);
        var hi = new[] { Mon(0, 0, 192) };
        h.Refresh(WorldGeometry.FromMonitors(hi), hi, new HashSet<int>());
        h.PropSize(PropKind.House).ShouldBe(ScalePolicy.WindowSize(192));
    }

    [Fact]
    public void High_dpi_monitor_uses_scaled_size_at_init()
    {
        var m = new[] { Mon(0, 0, 192) };
        using var h = Make(Empty(), m);
        h.PropSize(PropKind.Bowl).ShouldBe(ScalePolicy.WindowSize(192));
    }

    [Fact]
    public void Dispose_is_idempotent_and_methods_become_noops()
    {
        var h = Make(Empty(), One());
        h.Dispose();
        Should.NotThrow(() => h.Dispose());
        Should.NotThrow(() => h.SetBowlFull(true));
        h.FoodTarget.ShouldBeNull();
    }

    // ---- Task 2: click, drag, glide, fullscreen gate ----

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    private const uint WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202;

    private static void Click(PropsHost h, PropKind k)
    {
        var hwnd = h.WindowOf(k).Hwnd;
        SendMessage(hwnd, WM_LBUTTONDOWN, 1, 0);
        SendMessage(hwnd, WM_LBUTTONUP, 0, 0);
    }

    [Fact]
    public void Plain_click_raises_only_its_own_event_and_no_Changed()
    {
        using var h = Make(Empty(), One());
        int bowl = 0, house = 0, changed = 0;
        h.BowlClicked += () => bowl++;
        h.HouseClicked += () => house++;
        h.Changed += () => changed++;
        Click(h, PropKind.Bowl);
        (bowl, house).ShouldBe((1, 0));
        Click(h, PropKind.House);
        (bowl, house).ShouldBe((1, 1));
        changed.ShouldBe(0);
    }

    [Fact]
    public void Drag_moves_and_snaps_on_release_and_raises_Changed_once()
    {
        var m = One();
        using var h = Make(Empty(), m);
        int changed = 0, clicks = 0;
        h.Changed += () => changed++;
        h.BowlClicked += () => clicks++;
        var before = h.WriteTo(Empty()).BowlX!.Value;
        var c = new PxPoint(OX + 500, OY + 900);
        h.PointerDown(PropKind.Bowl, c);
        h.IsAnimating.ShouldBeFalse(); // pressed but below the 4 px threshold
        h.PointerMove(PropKind.Bowl, new PxPoint(c.X + 200, c.Y - 30));
        h.IsAnimating.ShouldBeTrue();
        h.PointerUp(PropKind.Bowl, new PxPoint(c.X + 200, c.Y - 30));
        h.IsAnimating.ShouldBeFalse();
        var after = h.WriteTo(Empty());
        after.BowlX!.Value.ShouldNotBe(before);
        after.BowlY.ShouldBe(m[0].WorkArea.Bottom);
        changed.ShouldBe(1);
        clicks.ShouldBe(0);
    }

    [Fact]
    public void Orphaned_window_top_prop_glides_to_floor()
    {
        var m = One();
        var floor = m[0].WorkArea.Bottom;
        var topY = floor - 300;
        var seg = new SurfaceSegment(7, OX + 200, OX + 900, topY);
        var world = WorldGeometry.FromMonitors(m).WithSurfaces(new[] { seg });
        var s = Empty() with { HouseX = OX + 400, HouseY = topY, BowlX = OX + 1500, BowlY = floor };
        using var h = new PropsHost();
        h.Initialize(s, world, m, OX + 960, floor);
        h.HomeTarget!.Value.SurfaceId.ShouldBe(7L);
        h.Refresh(world, m, new HashSet<int>());
        h.IsAnimating.ShouldBeFalse(); // still supported

        int changed = 0;
        h.Changed += () => changed++;
        var gone = WorldGeometry.FromMonitors(m);
        h.Refresh(gone, m, new HashSet<int>());
        h.IsAnimating.ShouldBeTrue();
        var sw = Stopwatch.StartNew();
        while (h.IsAnimating && sw.ElapsedMilliseconds < 3000)
        {
            h.Step();
            Thread.Sleep(5);
        }
        h.IsAnimating.ShouldBeFalse();
        changed.ShouldBe(1);
        h.HomeTarget!.Value.FeetY.ShouldBe(floor);
        h.HomeTarget!.Value.SurfaceId.ShouldBeNull();
    }

    [Fact]
    public void Fullscreen_hides_only_the_prop_on_that_monitor_and_is_idempotent()
    {
        var m = Two();
        var floor = m[0].WorkArea.Bottom;
        var s = Empty() with { HouseX = OX + 400, HouseY = floor, BowlX = OX + 1920 + 500, BowlY = floor };
        using var h = Make(s, m);
        h.SetBowlFull(true);
        var w = WorldGeometry.FromMonitors(m);

        h.Refresh(w, m, new HashSet<int> { 0 });
        h.WindowOf(PropKind.House).IsVisible.ShouldBeFalse();
        h.WindowOf(PropKind.Bowl).IsVisible.ShouldBeTrue();
        h.HomeTarget.ShouldBeNull();
        h.FoodTarget.ShouldNotBeNull();
        h.IsAnimating.ShouldBeFalse();
        h.Refresh(w, m, new HashSet<int> { 0 });
        h.WindowOf(PropKind.House).IsVisible.ShouldBeFalse();

        h.Refresh(w, m, new HashSet<int>());
        h.WindowOf(PropKind.House).IsVisible.ShouldBeTrue();
        h.HomeTarget.ShouldNotBeNull();
        h.Refresh(w, m, new HashSet<int>());
        h.WindowOf(PropKind.House).IsVisible.ShouldBeTrue();
    }

    [Fact]
    public void Hidden_bowl_offers_no_food_target()
    {
        var m = One();
        using var h = Make(Empty(), m);
        h.SetBowlFull(true);
        h.Refresh(WorldGeometry.FromMonitors(m), m, new HashSet<int> { 0 });
        h.FoodTarget.ShouldBeNull();
        h.HomeTarget.ShouldBeNull();
    }

    [Fact]
    public void Monitor_index_is_re_resolved_after_layout_change()
    {
        var m = Two();
        var floor = m[0].WorkArea.Bottom;
        var s = Empty() with { HouseX = OX + 400, HouseY = floor, BowlX = OX + 1920 + 500, BowlY = floor };
        using var h = Make(s, m);
        var swapped = new[]
        {
            m[0] with { Index = 1, IsPrimary = false },
            m[1] with { Index = 0, IsPrimary = true },
        };
        h.Refresh(WorldGeometry.FromMonitors(swapped), swapped, new HashSet<int> { 1 });
        h.WindowOf(PropKind.House).IsVisible.ShouldBeFalse();
        h.WindowOf(PropKind.Bowl).IsVisible.ShouldBeTrue();
    }

    private static PropsHost MakePlaced(IReadOnlyList<MonitorInfo> m)
    {
        var floor = m[0].WorkArea.Bottom;
        return Make(Empty() with { HouseX = OX + 400, HouseY = floor, BowlX = OX + 1500, BowlY = floor }, m);
    }

    [Fact]
    public void Conceal_hides_both_and_is_idempotent_and_unconceal_restores()
    {
        var m = One();
        using var h = MakePlaced(m);
        h.SetConcealed(true);
        h.SetConcealed(true);
        h.IsConcealed.ShouldBeTrue();
        h.WindowOf(PropKind.House).IsVisible.ShouldBeFalse();
        h.WindowOf(PropKind.Bowl).IsVisible.ShouldBeFalse();
        h.SetConcealed(false);
        h.WindowOf(PropKind.House).IsVisible.ShouldBeTrue();
        h.WindowOf(PropKind.Bowl).IsVisible.ShouldBeTrue();
    }

    [Fact]
    public void Refresh_and_fullscreen_show_transition_stay_hidden_while_concealed()
    {
        var m = Two();
        var floor = m[0].WorkArea.Bottom;
        var s = Empty() with { HouseX = OX + 400, HouseY = floor, BowlX = OX + 1920 + 500, BowlY = floor };
        using var h = Make(s, m);
        var w = WorldGeometry.FromMonitors(m);
        h.Refresh(w, m, new HashSet<int> { 0 });
        h.SetConcealed(true);
        h.Refresh(w, m, new HashSet<int>());
        h.WindowOf(PropKind.House).IsVisible.ShouldBeFalse();
        h.WindowOf(PropKind.Bowl).IsVisible.ShouldBeFalse();
        h.SetConcealed(false);
        h.WindowOf(PropKind.House).IsVisible.ShouldBeTrue();
    }

    [Fact]
    public void Unconceal_keeps_fullscreen_hidden_prop_hidden_until_monitor_leaves()
    {
        var m = Two();
        var floor = m[0].WorkArea.Bottom;
        var s = Empty() with { HouseX = OX + 400, HouseY = floor, BowlX = OX + 1920 + 500, BowlY = floor };
        using var h = Make(s, m);
        var w = WorldGeometry.FromMonitors(m);
        h.SetConcealed(true);
        h.Refresh(w, m, new HashSet<int> { 0 });
        h.SetConcealed(false);
        h.WindowOf(PropKind.House).IsVisible.ShouldBeFalse();
        h.WindowOf(PropKind.Bowl).IsVisible.ShouldBeTrue();
        h.Refresh(w, m, new HashSet<int>());
        h.WindowOf(PropKind.House).IsVisible.ShouldBeTrue();
    }

    [Fact]
    public void SetBowlFull_while_concealed_does_not_show_bowl()
    {
        var m = One();
        using var h = MakePlaced(m);
        h.SetConcealed(true);
        h.SetBowlFull(true);
        h.WindowOf(PropKind.Bowl).IsVisible.ShouldBeFalse();
        h.FoodTarget.ShouldBeNull();
        h.SetConcealed(false);
        h.WindowOf(PropKind.Bowl).IsVisible.ShouldBeTrue();
        h.FoodTarget.ShouldNotBeNull();
    }

    [Fact]
    public void Pointer_on_concealed_prop_is_ignored()
    {
        var m = One();
        using var h = MakePlaced(m);
        int clicks = 0;
        h.BowlClicked += () => clicks++;
        h.SetConcealed(true);
        var c = new PxPoint(OX + 1500, m[0].WorkArea.Bottom - 10);
        h.PointerDown(PropKind.Bowl, c);
        h.PointerUp(PropKind.Bowl, c);
        clicks.ShouldBe(0);
    }

    [Fact]
    public void User_scale_changes_prop_size_and_normalises()
    {
        var m = One();
        using var h = MakePlaced(m);
        h.PropSize(PropKind.House).ShouldBe(ScalePolicy.WindowSize(96, 100));
        h.SetUserScalePercent(150);
        h.Refresh(WorldGeometry.FromMonitors(m), m, new HashSet<int>());
        h.PropSize(PropKind.House).ShouldBe(ScalePolicy.WindowSize(96, 150));
        h.SetUserScalePercent(999);
        h.PropSize(PropKind.Bowl).ShouldBe(ScalePolicy.WindowSize(96, 150)); // 999 snaps to the 150% maximum
        h.SetUserScalePercent(50);
        h.PropSize(PropKind.House).ShouldBe(32); // 50% at 96 DPI
        h.SetUserScalePercent(150);
        h.PropSize(PropKind.House).ShouldBe(96);
    }

    [Fact]
    public void Initialize_while_concealed_keeps_windows_hidden()
    {
        var m = One();
        using var h = new PropsHost();
        h.SetConcealed(true);
        var (cx, feet) = Pet(m);
        h.Initialize(Empty(), WorldGeometry.FromMonitors(m), m, cx, feet);
        h.WindowOf(PropKind.House).IsVisible.ShouldBeFalse();
    }
}

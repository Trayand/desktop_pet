using DesktopPet.Core.Shell;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class ShellPreconditionsTests
{
    private static readonly PxRect Work = new(0, 0, 1920, 1080);
    private static readonly IReadOnlyList<PxRect> Works = new[] { Work };
    private static readonly IReadOnlyList<PxRect> None = Array.Empty<PxRect>();

    private static IconSnapshot Ic(string h, int x, int y, bool fs = true) => new(h, x, y, fs);

    // Off-grid icons (irregular remainders) so the heuristic does not trigger.
    private static IconSnapshot[] Scattered() => new[] { Ic("a", 13, 40), Ic("b", 250, 77), Ic("c", 401, 300) };

    private static DesktopSnapshot Snap(IEnumerable<IconSnapshot>? icons = null, bool auto = false,
        bool? snap = false, bool hidden = false) =>
        DesktopSnapshot.Create(icons ?? Scattered(), 75, 75, 75, 75, 48, auto, snap, hidden);

    [Fact]
    public void Ready_when_all_clear()
        => ShellPreconditions.Evaluate(ShellHealthState.Healthy, Snap()).ShouldBe(IconShellState.Ready);

    [Theory]
    [InlineData(ShellHealthState.NotReady)]
    [InlineData(ShellHealthState.CoolingDown)]
    [InlineData(ShellHealthState.DisabledUntilRestart)]
    public void Unhealthy_is_not_ready(ShellHealthState h)
        => ShellPreconditions.Evaluate(h, Snap()).ShouldBe(IconShellState.NotReady);

    [Fact]
    public void Null_snapshot_is_not_ready()
        => ShellPreconditions.Evaluate(ShellHealthState.Healthy, null).ShouldBe(IconShellState.NotReady);

    [Fact]
    public void Hidden_icons_denied()
        => ShellPreconditions.Evaluate(ShellHealthState.Healthy, Snap(hidden: true)).ShouldBe(IconShellState.IconsHidden);

    [Fact]
    public void Auto_arrange_denied()
        => ShellPreconditions.Evaluate(ShellHealthState.Healthy, Snap(auto: true)).ShouldBe(IconShellState.AutoArrangeOn);

    [Fact]
    public void Snap_unreadable_fails_closed()
        => ShellPreconditions.Evaluate(ShellHealthState.Healthy, Snap(snap: null)).ShouldBe(IconShellState.AlignToGridOn);

    [Fact]
    public void Snap_true_denied()
        => ShellPreconditions.Evaluate(ShellHealthState.Healthy, Snap(snap: true)).ShouldBe(IconShellState.AlignToGridOn);

    [Fact]
    public void Grid_heuristic_denies_when_all_on_grid()
    {
        var icons = new[] { Ic("a", 0, 0), Ic("b", 75, 0), Ic("c", 150, 225) };
        ShellPreconditions.Evaluate(ShellHealthState.Healthy, Snap(icons)).ShouldBe(IconShellState.AlignToGridOn);
    }

    [Fact]
    public void Order_not_ready_beats_hidden_beats_auto_beats_grid()
    {
        ShellPreconditions.Evaluate(ShellHealthState.NotReady, Snap(auto: true, hidden: true))
            .ShouldBe(IconShellState.NotReady);
        ShellPreconditions.Evaluate(ShellHealthState.Healthy, Snap(auto: true, hidden: true, snap: true))
            .ShouldBe(IconShellState.IconsHidden);
        ShellPreconditions.Evaluate(ShellHealthState.Healthy, Snap(auto: true, snap: true))
            .ShouldBe(IconShellState.AutoArrangeOn);
    }

    [Fact]
    public void Few_icons_cannot_decide_so_fail_closed()
        => ShellPreconditions.LooksAlignedToGrid(Snap(new[] { Ic("a", 13, 40), Ic("b", 250, 77) })).ShouldBeTrue();

    [Fact]
    public void Breaking_either_axis_is_not_aligned()
    {
        var x = new[] { Ic("a", 0, 0), Ic("b", 75, 75), Ic("c", 151, 150) };
        var y = new[] { Ic("a", 0, 0), Ic("b", 75, 75), Ic("c", 150, 151) };
        ShellPreconditions.LooksAlignedToGrid(Snap(x)).ShouldBeFalse();
        ShellPreconditions.LooksAlignedToGrid(Snap(y)).ShouldBeFalse();
    }

    [Fact]
    public void Consistent_nonzero_remainder_is_aligned()
    {
        var icons = new[] { Ic("a", 10, 20), Ic("b", 85, 95), Ic("c", 160, 20) };
        ShellPreconditions.LooksAlignedToGrid(Snap(icons)).ShouldBeTrue();
    }

    [Fact]
    public void Non_positive_spacing_is_aligned()
    {
        var s = DesktopSnapshot.Create(Scattered(), 0, 0, 0, 0, 48);
        ShellPreconditions.LooksAlignedToGrid(s).ShouldBeTrue();
    }

    [Fact]
    public void Negative_coordinates_use_positive_modulo()
    {
        var icons = new[] { Ic("a", -75, 0), Ic("b", 0, 75), Ic("c", 75, 150) };
        ShellPreconditions.LooksAlignedToGrid(Snap(icons)).ShouldBeTrue();
    }

    [Fact]
    public void CanPlace_ok()
        => ShellPreconditions.CanPlace(Snap(), "a", new PxPoint(900, 500), Works, None, 48).ShouldBe(WriteCheck.Ok);

    [Fact]
    public void CanPlace_duplicate_hash_ambiguous()
    {
        var s = Snap(new[] { Ic("a", 13, 40), Ic("a", 250, 77), Ic("c", 401, 300) });
        ShellPreconditions.CanPlace(s, "a", new PxPoint(900, 500), Works, None, 48).ShouldBe(WriteCheck.AmbiguousHash);
    }

    [Fact]
    public void CanPlace_absent_missing()
        => ShellPreconditions.CanPlace(Snap(), "zz", new PxPoint(900, 500), Works, None, 48).ShouldBe(WriteCheck.MissingIcon);

    [Fact]
    public void CanPlace_non_filesystem_refused()
    {
        var s = Snap(new[] { Ic("a", 13, 40, fs: false), Ic("b", 250, 77), Ic("c", 401, 300) });
        ShellPreconditions.CanPlace(s, "a", new PxPoint(900, 500), Works, None, 48).ShouldBe(WriteCheck.NotFileSystem);
    }

    [Fact]
    public void CanPlace_off_screen_partially_or_fully()
    {
        ShellPreconditions.CanPlace(Snap(), "a", new PxPoint(1900, 500), Works, None, 48).ShouldBe(WriteCheck.OffScreen);
        ShellPreconditions.CanPlace(Snap(), "a", new PxPoint(-5, 500), Works, None, 48).ShouldBe(WriteCheck.OffScreen);
        ShellPreconditions.CanPlace(Snap(), "a", new PxPoint(900, 500), Array.Empty<PxRect>(), None, 48)
            .ShouldBe(WriteCheck.OffScreen);
    }

    [Fact]
    public void CanPlace_covered_by_occluder_centre()
    {
        var occ = new[] { new PxRect(880, 480, 1000, 600) };
        ShellPreconditions.CanPlace(Snap(), "a", new PxPoint(900, 500), Works, occ, 48).ShouldBe(WriteCheck.Covered);
    }

    [Fact]
    public void CanPlace_occupied_by_other_icon_but_not_self()
    {
        ShellPreconditions.CanPlace(Snap(), "a", new PxPoint(260, 80), Works, None, 48).ShouldBe(WriteCheck.Occupied);
        // moving onto its own current position is not "occupied"
        ShellPreconditions.CanPlace(Snap(), "a", new PxPoint(13, 40), Works, None, 48).ShouldBe(WriteCheck.Ok);
    }

    [Fact]
    public void Extreme_values_do_not_overflow()
    {
        var s = Snap(new[] { Ic("a", int.MaxValue, int.MinValue), Ic("b", int.MinValue, int.MaxValue), Ic("c", 5, 5) });
        ShellPreconditions.CanPlace(s, "a", new PxPoint(int.MaxValue, int.MaxValue), Works, None, int.MaxValue)
            .ShouldBe(WriteCheck.OffScreen);
        ShellPreconditions.CanPlace(s, "a", new PxPoint(int.MinValue, int.MinValue), Works, None, 48)
            .ShouldBe(WriteCheck.OffScreen);
        var big = new[] { new PxRect(int.MinValue, int.MinValue, int.MaxValue, int.MaxValue) };
        Should.NotThrow(() => ShellPreconditions.CanPlace(s, "a", new PxPoint(int.MaxValue, 0), big, big, 48));
        Should.NotThrow(() => ShellPreconditions.LooksAlignedToGrid(s));
    }
}

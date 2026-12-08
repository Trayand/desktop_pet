using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using Xunit;

namespace DesktopPet.Core.Tests;

public class IconPrankPlannerTests
{
    private static readonly PxRect[] Work = { new(0, 0, 1920, 1040) };
    private static readonly PxRect[] NoOcc = Array.Empty<PxRect>();

    // Icons laid out with an odd offset so the grid heuristic is irrelevant to the planner.
    private static DesktopSnapshot Snap(int count = 6, bool hidden = false, bool fileSystem = true)
    {
        var icons = Enumerable.Range(0, count)
            .Select(i => new IconSnapshot("h" + i, 600 + (i % 3) * 75, 400 + (i / 3) * 75, fileSystem));
        return DesktopSnapshot.Create(icons, 75, 75, 75, 75, 32, false, false, hidden);
    }

    [Fact]
    public void Max_is_two() => Assert.Equal(2, IconPrankPlanner.MaxIconsAtOnce);

    [Fact]
    public void Empty_snapshot_gives_no_moves() =>
        Assert.Empty(IconPrankPlanner.Plan(Snap(0), Work, NoOcc, new Random(1)));

    [Fact]
    public void Hidden_icons_give_no_moves() =>
        Assert.Empty(IconPrankPlanner.Plan(Snap(hidden: true), Work, NoOcc, new Random(1)));

    [Fact]
    public void Non_file_system_icons_are_never_moved() =>
        Assert.Empty(IconPrankPlanner.Plan(Snap(fileSystem: false), Work, NoOcc, new Random(1)));

    [Fact]
    public void Never_more_than_two_even_with_400_icons()
    {
        var icons = Enumerable.Range(0, 400)
            .Select(i => new IconSnapshot("h" + i, 5 + (i % 20) * 75, 5 + (i / 20) * 40, true));
        var snap = DesktopSnapshot.Create(icons, 75, 75, 75, 75, 32, false, false);
        for (var seed = 0; seed < 20; seed++)
            Assert.True(IconPrankPlanner.Plan(snap, Work, NoOcc, new Random(seed)).Count <= 2);
    }

    [Fact]
    public void Deterministic_for_a_seed()
    {
        var a = IconPrankPlanner.Plan(Snap(), Work, NoOcc, new Random(7));
        var b = IconPrankPlanner.Plan(Snap(), Work, NoOcc, new Random(7));
        Assert.Equal(a, b);
    }

    [Fact]
    public void Offsets_are_one_to_three_cells_and_never_zero()
    {
        for (var seed = 0; seed < 50; seed++)
            foreach (var m in IconPrankPlanner.Plan(Snap(), Work, NoOcc, new Random(seed)))
            {
                var cx = (m.To.X - m.From.X) / 75;
                var cy = (m.To.Y - m.From.Y) / 75;
                Assert.Equal(0, (m.To.X - m.From.X) % 75);
                Assert.Equal(0, (m.To.Y - m.From.Y) % 75);
                Assert.True(Math.Abs(cx) <= 3 && Math.Abs(cy) <= 3);
                Assert.True(cx != 0 || cy != 0);
            }
    }

    [Fact]
    public void Destinations_pass_can_place()
    {
        var snap = Snap();
        for (var seed = 0; seed < 50; seed++)
            foreach (var m in IconPrankPlanner.Plan(snap, Work, NoOcc, new Random(seed)))
                Assert.Equal(WriteCheck.Ok, ShellPreconditions.CanPlace(snap, m.NameHash, m.To, Work, NoOcc, 32));
    }

    [Fact]
    public void No_shared_destination_and_no_swap()
    {
        for (var seed = 0; seed < 100; seed++)
        {
            var plan = IconPrankPlanner.Plan(Snap(), Work, NoOcc, new Random(seed));
            if (plan.Count < 2) continue;
            Assert.NotEqual(plan[0].To, plan[1].To);
            Assert.NotEqual(plan[0].To, plan[1].From);
            Assert.NotEqual(plan[1].To, plan[0].From);
        }
    }

    [Fact]
    public void Duplicate_hashes_are_skipped()
    {
        var icons = new[]
        {
            new IconSnapshot("dup", 600, 400, true), new IconSnapshot("dup", 675, 400, true),
        };
        var snap = DesktopSnapshot.Create(icons, 75, 75, 75, 75, 32, false, false);
        Assert.Empty(IconPrankPlanner.Plan(snap, Work, NoOcc, new Random(1)));
    }

    [Fact]
    public void Fully_covered_work_area_gives_no_moves()
    {
        var occ = new[] { new PxRect(-5000, -5000, 5000, 5000) };
        Assert.Empty(IconPrankPlanner.Plan(Snap(), Work, occ, new Random(1)));
    }

    [Fact]
    public void Zero_default_spacing_gives_no_moves()
    {
        var snap = DesktopSnapshot.Create(Snap().Icons, 0, 0, 0, 0, 32, false, false);
        Assert.Empty(IconPrankPlanner.Plan(snap, Work, NoOcc, new Random(1)));
    }
}

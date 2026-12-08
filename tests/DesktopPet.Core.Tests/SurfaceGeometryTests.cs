using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class SurfaceGeometryTests
{
    private const int W = TestLayouts.BodyW;
    private const int S = TestLayouts.Size;
    private const int Min = W + 16;

    private static readonly PxRect Work = new(0, 0, 1920, 1032);
    private static readonly MonitorInfo[] Mons = { TestLayouts.Mon(0, TestLayouts.Full, Work, primary: true) };
    private static readonly WorldGeometry World = TestLayouts.Wg(Work);

    private static WindowFacts Win(long id, PxRect r, bool iconic = false, bool cloaked = false, bool tool = false,
        WindowShellKind shell = WindowShellKind.None) =>
        new(id, r, r, true, iconic, cloaked, tool, false, shell);

    private static IReadOnlyList<SurfaceSegment> Run(params WindowFacts[] z) =>
        SurfaceGeometry.TopSegments(z, Mons, World, W, S, Min);

    [Fact]
    public void Single_window_one_segment()
    {
        var s = Run(Win(1, new PxRect(100, 300, 900, 700)));
        s.ShouldBe(new[] { new SurfaceSegment(1, 100, 900, 300) });
    }

    [Fact]
    public void Left_cover_leaves_right_piece()
    {
        var s = Run(Win(2, new PxRect(0, 250, 500, 800)), Win(1, new PxRect(100, 300, 900, 700)));
        s.ShouldBe(new[] { new SurfaceSegment(2, 0, 500, 250), new SurfaceSegment(1, 500, 900, 300) });
    }

    [Fact]
    public void Middle_cover_splits()
    {
        var s = Run(Win(2, new PxRect(300, 250, 600, 800)), Win(1, new PxRect(100, 300, 900, 700)));
        s.Where(x => x.Id == 1).Select(x => (x.X0, x.X1)).ToArray().ShouldBe(new[] { (100, 300), (600, 900) });
    }

    [Fact]
    public void Full_cover_removes()
    {
        var s = Run(Win(2, new PxRect(0, 250, 1000, 800)), Win(1, new PxRect(100, 300, 900, 700)));
        s.Any(x => x.Id == 1).ShouldBeFalse();
    }

    [Fact]
    public void Higher_window_starting_below_top_does_not_occlude()
    {
        var s = Run(Win(2, new PxRect(0, 400, 1000, 800)), Win(1, new PxRect(100, 300, 900, 700)));
        s.Single(x => x.Id == 1).ShouldBe(new SurfaceSegment(1, 100, 900, 300));
    }

    [Fact]
    public void Lower_window_never_occludes_higher()
    {
        var s = Run(Win(1, new PxRect(100, 300, 900, 700)), Win(2, new PxRect(0, 250, 1000, 800)));
        s.Single(x => x.Id == 1).ShouldBe(new SurfaceSegment(1, 100, 900, 300));
    }

    [Fact]
    public void Narrow_pieces_dropped()
    {
        var s = Run(Win(2, new PxRect(0, 250, 880, 800)), Win(1, new PxRect(100, 300, 900, 700)));
        s.Any(x => x.Id == 1).ShouldBeFalse();
    }

    [Fact]
    public void Taskbar_occludes_but_yields_nothing()
    {
        var s = Run(Win(9, new PxRect(0, 280, 1920, 400), shell: WindowShellKind.Taskbar),
            Win(1, new PxRect(100, 300, 900, 700)));
        s.ShouldBeEmpty();
    }

    [Fact]
    public void Non_floor_windows_yield_nothing()
    {
        var r = new PxRect(100, 300, 900, 700);
        Run(Win(1, r, iconic: true)).ShouldBeEmpty();
        Run(Win(1, r, cloaked: true)).ShouldBeEmpty();
        Run(Win(1, r, tool: true)).ShouldBeEmpty();
        Run(Win(1, r, shell: WindowShellKind.Desktop)).ShouldBeEmpty();
        Run(Win(1, r, shell: WindowShellKind.Taskbar)).ShouldBeEmpty();
    }

    [Fact]
    public void Top_outside_monitors_yields_nothing()
        => Run(Win(1, new PxRect(2000, 300, 2800, 700))).ShouldBeEmpty();

    [Fact]
    public void Top_at_work_area_bottom_yields_nothing()
        => Run(Win(1, new PxRect(100, 1032, 900, 1070))).ShouldBeEmpty();

    [Fact]
    public void Top_too_close_to_screen_top_dropped()
    {
        Run(Win(1, new PxRect(0, 0, 1920, 900))).ShouldBeEmpty();
        Run(Win(1, new PxRect(0, 20, 1920, 900))).ShouldBeEmpty();
        Run(Win(1, new PxRect(0, 64, 1920, 900))).Count.ShouldBe(1);
    }

    [Fact]
    public void More_than_512_windows_bounded()
    {
        var z = new List<WindowFacts>();
        for (var i = 0; i < 600; i++) z.Add(Win(i + 1, new PxRect(100, 300 + (i % 100), 900, 800)));
        var s = SurfaceGeometry.TopSegments(z, Mons, World, W, S, Min);
        s.All(x => x.Id <= SurfaceGeometry.MaxWindows).ShouldBeTrue();
    }

    [Fact]
    public void Translate_shifts_only_that_id()
    {
        var segs = new[] { new SurfaceSegment(1, 100, 200, 300), new SurfaceSegment(2, 0, 50, 10) };
        var t = SurfaceGeometry.TranslateWindow(segs, 1, 5, -3);
        t[0].ShouldBe(new SurfaceSegment(1, 105, 205, 297));
        t[1].ShouldBe(segs[1]);
        segs[0].X0.ShouldBe(100);
    }

    [Fact]
    public void SupportsAt_rules()
    {
        var segs = new[] { new SurfaceSegment(1, 100, 200, 300) };
        SurfaceGeometry.SupportsAt(segs, 1, 150.7, 301, 2).ShouldBeTrue();
        SurfaceGeometry.SupportsAt(segs, 2, 150, 300, 2).ShouldBeFalse();
        SurfaceGeometry.SupportsAt(segs, 1, 200, 300, 2).ShouldBeFalse();
        SurfaceGeometry.SupportsAt(segs, 1, 99.5, 300, 2).ShouldBeFalse();
        SurfaceGeometry.SupportsAt(segs, 1, 150, 303, 2).ShouldBeFalse();
    }

    [Fact]
    public void TouchesBand_rules()
    {
        var band = new PxRect(0, 1000, 1920, 1080);
        SurfaceGeometry.TouchesBand(null, new PxRect(0, 0, 100, 100), band).ShouldBeFalse();
        SurfaceGeometry.TouchesBand(null, new PxRect(0, 950, 100, 1001), band).ShouldBeTrue();
        SurfaceGeometry.TouchesBand(new PxRect(0, 950, 100, 1001), new PxRect(0, 0, 100, 100), band).ShouldBeTrue();
        SurfaceGeometry.TouchesBand(null, new PxRect(0, 900, 100, 1000), band).ShouldBeFalse();
    }
}

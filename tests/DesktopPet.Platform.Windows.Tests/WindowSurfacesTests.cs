using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class WindowSurfacesTests
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowW(string? cls, string? name);

    [DllImport("user32.dll")]
    private static extern nint GetDesktopWindow();

    [Fact]
    public void Enumerate_IsBoundedAndWellFormed()
    {
        var list = WindowSurfaces.Enumerate();
        list.Count.ShouldBeLessThanOrEqualTo(SurfaceGeometry.MaxWindows);
        foreach (var w in list)
        {
            w.Frame.Width.ShouldBeGreaterThan(0);
            w.Frame.Height.ShouldBeGreaterThan(0);
            w.Visible.ShouldBeTrue();
            w.Iconic.ShouldBeFalse();
        }
    }

    [Fact]
    public void Enumerate_SkipsOwnProcessWindows()
    {
        using var pet = PetWindow.Create();
        WindowSurfaces.Enumerate().ShouldNotContain(w => w.Id == (long)pet.Hwnd);
        WindowSurfaces.TryGetFacts((long)pet.Hwnd, out _).ShouldBeFalse();
    }

    [Fact]
    public void TryReadFrame_FalseForZeroAndDestroyed()
    {
        WindowSurfaces.TryReadFrame(0, out _).ShouldBeFalse();
        long destroyed;
        using (var pet = PetWindow.Create()) destroyed = (long)pet.Hwnd;
        WindowSurfaces.TryReadFrame(destroyed, out _).ShouldBeFalse();
    }

    [Fact]
    public void TryReadFrame_TrueForDesktopWindow()
    {
        WindowSurfaces.TryReadFrame(GetDesktopWindow(), out var f).ShouldBeTrue();
        f.Width.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void ClassifyShell_RecognisesTaskbarAndDesktop()
    {
        var tray = FindWindowW("Shell_TrayWnd", null);
        if (tray != 0) WindowSurfaces.ClassifyShell(tray).ShouldBe(WindowShellKind.Taskbar);
        var prog = FindWindowW("Progman", null);
        if (prog != 0) WindowSurfaces.ClassifyShell(prog).ShouldBe(WindowShellKind.Desktop);
        WindowSurfaces.ClassifyShell(0).ShouldBe(WindowShellKind.None);
    }

    private static readonly PxRect Full = new(0, 0, 1919, 1080);

    [Theory]
    [InlineData(0x00080020L, true)]   // LAYERED | TRANSPARENT (overlay style)
    [InlineData(0x08080028L, true)]   // + NOACTIVATE | TOPMOST
    [InlineData(0x08080080L, true)]   // NVIDIA CEF-OSC-WIDGET: LAYERED | NOACTIVATE | TOOLWINDOW
    [InlineData(0x08000080L, false)]  // no layered
    [InlineData(0x00080080L, false)]  // layered tool window, activatable
    [InlineData(0x00080000L, false)]  // layered only
    [InlineData(0x00000020L, false)]  // transparent only
    [InlineData(0x00000000L, false)]
    public void BuildFacts_ClickThroughFromExStyle(long ex, bool expected) =>
        WindowSurfaces.BuildFacts(1, Full, Full, false, ex, WindowShellKind.None).ClickThrough.ShouldBe(expected);

    [Fact]
    public void BuildFacts_CarriesOtherBits()
    {
        var f = WindowSurfaces.BuildFacts(7, Full, Full, true, 0x88L, WindowShellKind.Taskbar);
        f.Id.ShouldBe(7);
        f.Cloaked.ShouldBeTrue();
        f.ToolWindow.ShouldBeTrue();
        f.Topmost.ShouldBeTrue();
        f.Shell.ShouldBe(WindowShellKind.Taskbar);
        f.ClickThrough.ShouldBeFalse();
    }

    [Fact]
    public void BuildFacts_OverlayFeedsPolicyAsNotFullscreen()
    {
        var m = new MonitorInfo(0, new PxRect(0, 0, 1920, 1080), new PxRect(0, 0, 1920, 1080), 96, true);
        var overlay = WindowSurfaces.BuildFacts(1, Full, Full, false, 0x08080028L, WindowShellKind.None);
        var opaque = WindowSurfaces.BuildFacts(2, Full, Full, false, 0L, WindowShellKind.None);
        FullscreenPolicy.FullscreenMonitors([m], [overlay]).ShouldBeEmpty();
        FullscreenPolicy.FullscreenMonitors([m], [overlay, opaque]).ShouldBe(new HashSet<int> { 0 });
    }

    [Fact]
    public void Readers_DoNotThrowOnBogusHandles()
    {
        WindowSurfaces.IsCloaked(0).ShouldBeFalse();
        WindowSurfaces.IsCloaked(0x7FFFFFF0).ShouldBeFalse();
        WindowSurfaces.TryGetFacts(0x7FFFFFF0, out _).ShouldBeFalse();
        WindowSurfaces.ClassifyShell(0x7FFFFFF0).ShouldBe(WindowShellKind.None);
        WindowSurfaces.GetForegroundId().ShouldBeGreaterThanOrEqualTo(0);
    }
}

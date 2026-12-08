#if DEBUG
using System.Runtime.InteropServices;
using System.Text;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class DebugOverlayStyleTests
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOPMOST = 0x8,
        WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder sb, int max);

    [Fact]
    public void Create_IsClickThroughToolWindowOfItsOwnClass()
    {
        using var w = DebugOverlayWindow.Create();
        var sb = new StringBuilder(64);
        GetClassName(w.Hwnd, sb, sb.Capacity);
        sb.ToString().ShouldBe("DesktopPet.DebugOverlay");
        sb.ToString().ShouldNotBe(PetWindow.ClassName);

        var ex = (long)GetWindowLongPtr(w.Hwnd, GWL_EXSTYLE);
        foreach (var flag in new[] { WS_EX_LAYERED, WS_EX_TRANSPARENT, WS_EX_TOPMOST, WS_EX_TOOLWINDOW, WS_EX_NOACTIVATE })
            (ex & flag).ShouldNotBe(0);
    }

    private static PetDiagnostics Snapshot(double fps, LoopMode mode = LoopMode.Idle)
    {
        var bounds = new PxRect(-1920, 0, 0, 1080);
        var mon = new MonitorInfo(2, bounds, bounds, 144, false);
        return new PetDiagnostics(fps, 1.2, mon, 3.0, new PxPoint(-1700, 640), mode,
            new PxRect(-1700, 640, -1572, 768), new PxRect(-1690, 650, -1600, 760));
    }

    [Fact]
    public void FormatLines_MatchesUiSpec()
    {
        DebugOverlayWindow.FormatLines(Snapshot(60.0)).ShouldBe(new[]
        {
            "FPS 60.0  frame 1.2 ms",
            "Mon 2 (-1920,0)  150%  scale 3.0x",
            "Pos -1700,640  Idle",
        });
    }

    [Fact]
    public void FormatLines_ZeroFps_ShowsIdle() =>
        DebugOverlayWindow.FormatLines(Snapshot(0))[0].ShouldBe("FPS 0 (idle)");

    [Theory]
    [InlineData(LoopMode.Active, "Active")]
    [InlineData(LoopMode.Paused, "Paused")]
    public void FormatLines_StateNames(LoopMode mode, string name) =>
        DebugOverlayWindow.FormatLines(Snapshot(30, mode))[2].ShouldEndWith(name);

    [Fact]
    public void Render_DoesNotThrow()
    {
        using var w = DebugOverlayWindow.Create();
        w.Render(Snapshot(60.0));
    }
}
#endif

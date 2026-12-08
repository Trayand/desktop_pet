using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class PetWindowTopmostTests
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_LAYERED = 0x80000, WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80,
        WS_EX_NOACTIVATE = 0x08000000;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hWnd, out RECT r);

    private static FrameBuffer Frame() => new() { Width = 4, Height = 4, Bgra = new byte[4 * 4 * 4] };

    [Fact]
    public void Reassert_KeepsStyleBits()
    {
        using var w = PetWindow.Create();
        w.Present(Frame(), new PxPoint(10, 10));
        w.ReassertTopmost().ShouldBeTrue();
        var ex = (long)GetWindowLongPtr(w.Hwnd, GWL_EXSTYLE);
        (ex & WS_EX_TOPMOST).ShouldNotBe(0);
        (ex & WS_EX_LAYERED).ShouldNotBe(0);
        (ex & WS_EX_TOOLWINDOW).ShouldNotBe(0);
        (ex & WS_EX_NOACTIVATE).ShouldNotBe(0);
    }

    [Fact]
    public void Reassert_DoesNotChangeForeground()
    {
        using var w = PetWindow.Create();
        w.Present(Frame(), new PxPoint(10, 10));
        var before = GetForegroundWindow();
        w.ReassertTopmost();
        GetForegroundWindow().ShouldBe(before);
    }

    [Fact]
    public void Reassert_DoesNotMoveOrResize()
    {
        using var w = PetWindow.Create();
        w.Present(Frame(), new PxPoint(10, 10));
        GetWindowRect(w.Hwnd, out var a);
        w.ReassertTopmost();
        GetWindowRect(w.Hwnd, out var b);
        b.ShouldBe(a);
    }

    [Fact]
    public void Reassert_WhileHidden_IsNoOp()
    {
        using var w = PetWindow.Create();
        w.Present(Frame(), new PxPoint(10, 10));
        w.SetVisible(false);
        w.ReassertTopmost().ShouldBeFalse();
    }

    [Fact]
    public void Reassert_AfterDispose_DoesNotThrow()
    {
        var w = PetWindow.Create();
        w.Dispose();
        Should.NotThrow(() => w.ReassertTopmost().ShouldBeFalse());
    }
}

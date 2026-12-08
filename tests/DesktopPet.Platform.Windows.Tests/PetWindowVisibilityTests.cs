using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class PetWindowVisibilityTests
{
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    private static FrameBuffer Frame() => new() { Width = 4, Height = 4, Bgra = new byte[4 * 4 * 4] };

    [Fact]
    public void AfterPresent_IsVisible()
    {
        using var w = PetWindow.Create();
        w.Present(Frame(), new PxPoint(10, 10));
        IsWindowVisible(w.Hwnd).ShouldBeTrue();
        w.IsVisible.ShouldBeTrue();
    }

    [Fact]
    public void SetVisibleFalse_HidesWithoutRecreating()
    {
        using var w = PetWindow.Create();
        w.Present(Frame(), new PxPoint(10, 10));
        var h = w.Hwnd;
        w.SetVisible(false);
        IsWindowVisible(w.Hwnd).ShouldBeFalse();
        w.IsVisible.ShouldBeFalse();
        w.Hwnd.ShouldBe(h);
    }

    [Fact]
    public void PresentWhileHidden_DoesNotReshow()
    {
        using var w = PetWindow.Create();
        var f = Frame();
        w.Present(f, new PxPoint(10, 10));
        w.SetVisible(false);
        w.Present(f, new PxPoint(10, 10));
        IsWindowVisible(w.Hwnd).ShouldBeFalse();
    }

    [Fact]
    public void SetVisibleTrue_ShowsWithoutActivating()
    {
        using var w = PetWindow.Create();
        var f = Frame();
        w.Present(f, new PxPoint(10, 10));
        w.SetVisible(false);
        var fg = GetForegroundWindow();
        w.SetVisible(true);
        IsWindowVisible(w.Hwnd).ShouldBeTrue();
        GetForegroundWindow().ShouldBe(fg);
        Should.NotThrow(() => w.Present(f, new PxPoint(10, 10)));
        IsWindowVisible(w.Hwnd).ShouldBeTrue();
    }

    [Fact]
    public void RedundantCalls_AreNoOps()
    {
        using var w = PetWindow.Create();
        w.Present(Frame(), new PxPoint(10, 10));
        w.SetVisible(true);
        IsWindowVisible(w.Hwnd).ShouldBeTrue();
        w.SetVisible(false);
        w.SetVisible(false);
        IsWindowVisible(w.Hwnd).ShouldBeFalse();
    }

    [Fact]
    public void HiddenBeforeFirstPresent_StaysHiddenUntilShown()
    {
        using var w = PetWindow.Create();
        w.SetVisible(false);
        w.Present(Frame(), new PxPoint(10, 10));
        IsWindowVisible(w.Hwnd).ShouldBeFalse();
        w.SetVisible(true);
        IsWindowVisible(w.Hwnd).ShouldBeTrue();
    }

    [Fact]
    public void SetVisibleAfterDispose_Throws()
    {
        var w = PetWindow.Create();
        w.Dispose();
        Should.Throw<ObjectDisposedException>(() => w.SetVisible(false));
    }
}

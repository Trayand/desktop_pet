using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Windows.Win32.UI.WindowsAndMessaging;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class LayeredSpriteWindowTests
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_LAYERED = 0x80000, WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80,
        WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000, WS_EX_TRANSPARENT = 0x20;
    private const uint IDC_ARROW = 32512;
    private const string TestClass = "DesktopPet.TestSprite";

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint hWnd, uint msg, nint wParam, nint lParam);

    private delegate nint TestWndProc(nint hwnd, uint msg, nint wParam, nint lParam);

    // Kept alive for the whole process, like the real callers' static delegates.
    private static readonly TestWndProc s_proc = (h, m, w, l) => DefWindowProcW(h, m, w, l);
    private static readonly nint s_procPtr = Marshal.GetFunctionPointerForDelegate(s_proc);

    private static LayeredSpriteWindow NewWindow(WINDOW_EX_STYLE extra = default) =>
        LayeredSpriteWindow.Create(TestClass, s_procPtr, extra, IDC_ARROW);

    private static FrameBuffer Frame() => new() { Width = 8, Height = 8, Bgra = new byte[8 * 8 * 4] };

    [Fact]
    public void Create_HasRequiredStyles()
    {
        using var w = NewWindow();
        w.Hwnd.ShouldNotBe((nint)0);
        var ex = (long)GetWindowLongPtr(w.Hwnd, GWL_EXSTYLE);
        (ex & WS_EX_LAYERED).ShouldNotBe(0);
        (ex & WS_EX_TOPMOST).ShouldNotBe(0);
        (ex & WS_EX_TOOLWINDOW).ShouldNotBe(0);
        (ex & WS_EX_NOACTIVATE).ShouldNotBe(0);
        (ex & WS_EX_APPWINDOW).ShouldBe(0);
        (ex & WS_EX_TRANSPARENT).ShouldBe(0);
    }

    [Fact]
    public void ExtraExStyle_Transparent_IsApplied()
    {
        using var w = NewWindow(WINDOW_EX_STYLE.WS_EX_TRANSPARENT);
        ((long)GetWindowLongPtr(w.Hwnd, GWL_EXSTYLE) & WS_EX_TRANSPARENT).ShouldNotBe(0);
    }

    [Fact]
    public void SecondCreate_WithSameClassName_Succeeds()
    {
        using var a = NewWindow();
        using var b = NewWindow();
        a.Hwnd.ShouldNotBe((nint)0);
        b.Hwnd.ShouldNotBe((nint)0);
        b.Hwnd.ShouldNotBe(a.Hwnd);
    }

    [Fact]
    public void Present_ShowsWindow_AndDedupesIdenticalPresent()
    {
        using var w = NewWindow();
        var f = Frame();
        w.Present(f, new PxPoint(10, 10));
        w.IsVisible.ShouldBeTrue();
        IsWindowVisible(w.Hwnd).ShouldBeTrue();
        w.UpdateLayeredWindowCalls.ShouldBe(1);

        w.Present(f, new PxPoint(10, 10));
        w.UpdateLayeredWindowCalls.ShouldBe(1);

        w.Present(f, new PxPoint(20, 10));
        w.UpdateLayeredWindowCalls.ShouldBe(2);

        w.SetVisible(false);
        w.SetVisible(true);
        w.Present(f, new PxPoint(20, 10));
        w.UpdateLayeredWindowCalls.ShouldBe(3);
    }

    [Fact]
    public void SetVisible_HidesAndRedraws()
    {
        using var w = NewWindow();
        var f = Frame();
        w.Present(f, new PxPoint(5, 5));
        w.SetVisible(false);
        w.IsVisible.ShouldBeFalse();
        IsWindowVisible(w.Hwnd).ShouldBeFalse();
        w.SetVisible(true);
        w.Present(f, new PxPoint(5, 5));
        IsWindowVisible(w.Hwnd).ShouldBeTrue();
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        var w = NewWindow();
        w.Present(Frame(), new PxPoint(1, 1));
        w.Dispose();
        Should.NotThrow(() => w.Dispose());
    }

    [Fact]
    public void PetWindow_AndSecondSpriteClass_CoexistAndPetWindowRecreates()
    {
        var pet = PetWindow.Create();
        pet.Hwnd.ShouldNotBe((nint)0);
        using (var sprite = NewWindow())
            sprite.Hwnd.ShouldNotBe((nint)0);
        pet.Dispose();

        using var pet2 = PetWindow.Create();
        pet2.Hwnd.ShouldNotBe((nint)0);
    }
}

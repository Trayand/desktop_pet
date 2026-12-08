using System.Runtime.InteropServices;
using System.Text;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class PropWindowStyleTests
{
    private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    private const long WS_POPUP = 0x80000000L, WS_CAPTION = 0x00C00000L;
    private const long WS_EX_LAYERED = 0x80000, WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80,
        WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000, WS_EX_TRANSPARENT = 0x20;
    private const uint WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, WM_CAPTURECHANGED = 0x0215,
        WM_NCHITTEST = 0x0084, WM_MOUSEACTIVATE = 0x0021;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder sb, int max);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    private static FrameBuffer Frame() => new()
    {
        Width = 4, Height = 4, Bgra = new byte[64], OpaqueBounds = new PxRect(0, 0, 4, 4),
    };

    [Fact]
    public void Create_HasRequiredStyles()
    {
        using var w = PropWindow.Create(PropKind.House);
        w.Hwnd.ShouldNotBe((nint)0);
        w.Kind.ShouldBe(PropKind.House);
        var ex = (long)GetWindowLongPtr(w.Hwnd, GWL_EXSTYLE);
        (ex & WS_EX_LAYERED).ShouldNotBe(0);
        (ex & WS_EX_TOPMOST).ShouldNotBe(0);
        (ex & WS_EX_TOOLWINDOW).ShouldNotBe(0);
        (ex & WS_EX_NOACTIVATE).ShouldNotBe(0);
        (ex & WS_EX_APPWINDOW).ShouldBe(0);
        (ex & WS_EX_TRANSPARENT).ShouldBe(0);
        var style = (long)(uint)GetWindowLongPtr(w.Hwnd, GWL_STYLE);
        (style & WS_POPUP).ShouldNotBe(0);
        (style & WS_CAPTION).ShouldBe(0);
        var sb = new StringBuilder(64);
        GetClassName(w.Hwnd, sb, sb.Capacity);
        sb.ToString().ShouldBe("DesktopPet.PropWindow");
    }

    [Fact]
    public void Hittest_is_client_and_mouseactivate_is_noactivate()
    {
        using var w = PropWindow.Create(PropKind.Bowl);
        SendMessage(w.Hwnd, WM_NCHITTEST, 0, 0).ShouldBe((nint)1);      // HTCLIENT
        SendMessage(w.Hwnd, WM_MOUSEACTIVATE, 0, 0).ShouldBe((nint)3);  // MA_NOACTIVATE
    }

    [Fact]
    public void Down_then_Up_raises_each_once()
    {
        using var w = PropWindow.Create(PropKind.House);
        var c = new int[2];
        w.LeftButtonDown += _ => c[0]++;
        w.LeftButtonUp += _ => c[1]++;
        SendMessage(w.Hwnd, WM_LBUTTONDOWN, 1, 0);
        SendMessage(w.Hwnd, WM_LBUTTONUP, 0, 0);
        c[0].ShouldBe(1);
        c[1].ShouldBe(1);
    }

    [Fact]
    public void CaptureChanged_then_Up_raises_Up_once()
    {
        using var w = PropWindow.Create(PropKind.House);
        var up = 0;
        w.LeftButtonUp += _ => up++;
        SendMessage(w.Hwnd, WM_LBUTTONDOWN, 1, 0);
        SendMessage(w.Hwnd, WM_CAPTURECHANGED, 0, 0);
        SendMessage(w.Hwnd, WM_LBUTTONUP, 0, 0);
        up.ShouldBe(1);
    }

    [Fact]
    public void Throwing_handler_does_not_escape()
    {
        using var w = PropWindow.Create(PropKind.House);
        w.LeftButtonDown += _ => throw new InvalidOperationException("boom");
        Should.NotThrow(() => SendMessage(w.Hwnd, WM_LBUTTONDOWN, 1, 0));
        SendMessage(w.Hwnd, WM_LBUTTONUP, 0, 0);
    }

    [Fact]
    public void Two_instances_dispatch_to_their_own()
    {
        using var a = PropWindow.Create(PropKind.House);
        using var b = PropWindow.Create(PropKind.Bowl);
        var ca = 0; var cb = 0;
        a.LeftButtonDown += _ => ca++;
        b.LeftButtonDown += _ => cb++;
        SendMessage(a.Hwnd, WM_LBUTTONDOWN, 1, 0);
        SendMessage(a.Hwnd, WM_LBUTTONUP, 0, 0);
        ca.ShouldBe(1);
        cb.ShouldBe(0);
        SendMessage(b.Hwnd, WM_LBUTTONDOWN, 1, 0);
        SendMessage(b.Hwnd, WM_LBUTTONUP, 0, 0);
        cb.ShouldBe(1);
    }

    [Fact]
    public void Present_hide_and_idempotent_dispose()
    {
        var w = PropWindow.Create(PropKind.Bowl);
        w.Present(Frame(), new PxPoint(-3000, -3000));
        w.IsVisible.ShouldBeTrue();
        w.SetVisible(false);
        w.IsVisible.ShouldBeFalse();
        w.Dispose();
        Should.NotThrow(() => w.Dispose());
    }
}

using System.Runtime.InteropServices;
using System.Text;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class BubbleWindowTests
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_LAYERED = 0x80000, WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80,
        WS_EX_NOACTIVATE = 0x08000000, WS_EX_TRANSPARENT = 0x20;
    private const uint WM_LBUTTONUP = 0x0202;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder sb, int max);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hWnd);

    private static nint Lp(int x, int y) => (nint)(((y & 0xFFFF) << 16) | (x & 0xFFFF));

    private static long Ex(BubbleWindow w) => (long)GetWindowLongPtr(w.Hwnd, GWL_EXSTYLE);

    [Fact]
    public void Create_NonInteractive_IsClickThrough()
    {
        using var w = BubbleWindow.Create(false);
        var ex = Ex(w);
        (ex & WS_EX_LAYERED).ShouldNotBe(0);
        (ex & WS_EX_TOPMOST).ShouldNotBe(0);
        (ex & WS_EX_TOOLWINDOW).ShouldNotBe(0);
        (ex & WS_EX_NOACTIVATE).ShouldNotBe(0);
        (ex & WS_EX_TRANSPARENT).ShouldNotBe(0);
        w.IsInteractive.ShouldBeFalse();
    }

    [Fact]
    public void Create_Interactive_LacksTransparent_AndCoexists()
    {
        using var a = BubbleWindow.Create(false);
        using var b = BubbleWindow.Create(true);
        var ex = Ex(b);
        (ex & WS_EX_LAYERED).ShouldNotBe(0);
        (ex & WS_EX_TOPMOST).ShouldNotBe(0);
        (ex & WS_EX_TOOLWINDOW).ShouldNotBe(0);
        (ex & WS_EX_NOACTIVATE).ShouldNotBe(0);
        (ex & WS_EX_TRANSPARENT).ShouldBe(0);
        foreach (var w in new[] { a, b })
        {
            var sb = new StringBuilder(64);
            GetClassName(w.Hwnd, sb, sb.Capacity);
            sb.ToString().ShouldBe("DesktopPet.BubbleWindow");
        }
        a.Hwnd.ShouldNotBe(b.Hwnd);
    }

    [Fact]
    public void Interactive_ClickInsideRegions_RaisesChosenOnce()
    {
        using var w = BubbleWindow.Create(true);
        var r = BubbleLayout.QuitRegions(160, 60);
        w.SetRegions(r);
        var got = new List<QuitChoice>();
        w.Chosen += got.Add;

        SendMessage(w.Hwnd, WM_LBUTTONUP, 0, Lp(r.Bye.Center.X, r.Bye.Center.Y));
        got.ShouldBe([QuitChoice.Bye]);
        SendMessage(w.Hwnd, WM_LBUTTONUP, 0, Lp(r.Stay.Center.X, r.Stay.Center.Y));
        got.ShouldBe([QuitChoice.Bye, QuitChoice.Stay]);
    }

    [Fact]
    public void Interactive_ClickOutside_RaisesNothing()
    {
        using var w = BubbleWindow.Create(true);
        w.SetRegions(BubbleLayout.QuitRegions(160, 60));
        var count = 0;
        w.Chosen += _ => count++;
        SendMessage(w.Hwnd, WM_LBUTTONUP, 0, Lp(80, 3));
        count.ShouldBe(0);
    }

    [Fact]
    public void NonInteractive_NeverRaisesChosen()
    {
        using var w = BubbleWindow.Create(false);
        var r = BubbleLayout.QuitRegions(160, 60);
        w.SetRegions(r);
        var count = 0;
        w.Chosen += _ => count++;
        SendMessage(w.Hwnd, WM_LBUTTONUP, 0, Lp(r.Bye.Center.X, r.Bye.Center.Y));
        count.ShouldBe(0);
    }

    [Fact]
    public void Present_Dispose_AndDoubleDisposeAreSafe()
    {
        var w = BubbleWindow.Create(false);
        var (frame, _) = BubbleText.RenderQuit(1);
        w.Present(frame, new PxPoint(-30000, -30000)); // off-screen so no test window is ever visible
        IsWindow(w.Hwnd).ShouldBeTrue();
        var h = w.Hwnd;
        w.Dispose();
        IsWindow(h).ShouldBeFalse();
        Should.NotThrow(() => w.Dispose());
    }

    [Fact]
    public void ThrowingHandler_DoesNotPropagate()
    {
        using var w = BubbleWindow.Create(true);
        var r = BubbleLayout.QuitRegions(160, 60);
        w.SetRegions(r);
        w.Chosen += _ => throw new InvalidOperationException("boom");
        Should.NotThrow(() => SendMessage(w.Hwnd, WM_LBUTTONUP, 0, Lp(r.Bye.Center.X, r.Bye.Center.Y)));
    }
}

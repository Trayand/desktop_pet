using System.Runtime.InteropServices;
using System.Text;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// Toys (0.3.0): the ball window is a normal prop-like layered window (per-pixel hit test, draggable); the laser dot and falling
/// treats are fully click-through (WS_EX_TRANSPARENT + HTTRANSPARENT), so they can never block a click. Code-drawn sprites.
/// </summary>
public class ToyWindowTests
{
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_LAYERED = 0x80000, WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80,
        WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000, WS_EX_TRANSPARENT = 0x20;
    private const uint WM_NCHITTEST = 0x0084, WM_MOUSEACTIVATE = 0x0021, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder sb, int max);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Toy_windows_are_layered_topmost_tool_windows_that_never_activate(bool clickThrough)
    {
        using var w = ToyWindow.Create(clickThrough);
        w.Hwnd.ShouldNotBe((nint)0);
        var ex = (long)GetWindowLongPtr(w.Hwnd, GWL_EXSTYLE);
        (ex & WS_EX_LAYERED).ShouldNotBe(0);
        (ex & WS_EX_TOPMOST).ShouldNotBe(0);
        (ex & WS_EX_TOOLWINDOW).ShouldNotBe(0);
        (ex & WS_EX_NOACTIVATE).ShouldNotBe(0);
        (ex & WS_EX_APPWINDOW).ShouldBe(0);
        (ex & WS_EX_TRANSPARENT).ShouldBe(clickThrough ? WS_EX_TRANSPARENT : 0);
        var sb = new StringBuilder(64);
        GetClassName(w.Hwnd, sb, sb.Capacity);
        sb.ToString().ShouldBe(ToyWindow.ClassName);
        SendMessage(w.Hwnd, WM_MOUSEACTIVATE, 0, 0).ShouldBe((nint)3); // MA_NOACTIVATE
    }

    [Fact]
    public void Ball_window_takes_clicks_on_its_pixels_the_dot_never_does()
    {
        using var ball = ToyWindow.Create(clickThrough: false);
        using var dot = ToyWindow.Create(clickThrough: true);
        SendMessage(ball.Hwnd, WM_NCHITTEST, 0, 0).ShouldBe((nint)1); // HTCLIENT (the layered alpha decides per pixel)
        SendMessage(dot.Hwnd, WM_NCHITTEST, 0, 0).ShouldBe((nint)(-1)); // HTTRANSPARENT
    }

    [Fact]
    public void Click_through_window_raises_no_button_events()
    {
        using var dot = ToyWindow.Create(clickThrough: true);
        var events = 0;
        dot.LeftButtonDown += _ => events++;
        dot.LeftButtonUp += _ => events++;
        SendMessage(dot.Hwnd, WM_LBUTTONDOWN, 0, 0);
        SendMessage(dot.Hwnd, WM_LBUTTONUP, 0, 0);
        events.ShouldBe(0);
    }

    [Fact]
    public void Ball_window_raises_down_then_up_once()
    {
        using var ball = ToyWindow.Create(clickThrough: false);
        var log = new List<string>();
        ball.LeftButtonDown += _ => log.Add("down");
        ball.LeftButtonUp += _ => log.Add("up");
        SendMessage(ball.Hwnd, WM_LBUTTONDOWN, 0, 0);
        SendMessage(ball.Hwnd, WM_LBUTTONUP, 0, 0);
        log.ShouldBe(new[] { "down", "up" });
    }

    [Fact]
    public void Present_and_hide_work()
    {
        using var w = ToyWindow.Create(clickThrough: false);
        w.Present(ToySprites.Ball(24, 0), new PxPoint(-30000, -30000));
        w.SetVisible(true);
        w.IsVisible.ShouldBeTrue();
        w.SetVisible(false);
        w.IsVisible.ShouldBeFalse();
    }

    [Theory]
    [InlineData(12)]
    [InlineData(24)]
    public void Ball_is_round_opaque_and_spins_through_its_frames(int size)
    {
        var a = ToySprites.Ball(size, 0);
        a.Width.ShouldBe(size);
        a.Height.ShouldBe(size);
        (a.OpaqueBounds.Right - a.OpaqueBounds.Left).ShouldBeGreaterThanOrEqualTo(size - 2);
        Alpha(a, size / 2, size / 2).ShouldBe((byte)255);
        Alpha(a, 0, 0).ShouldBe((byte)0); // corner outside the circle
        var b = ToySprites.Ball(size, Math.PI / 2);
        a.Bgra.AsSpan().SequenceEqual(b.Bgra).ShouldBeFalse();
        ToySprites.Ball(size, Math.PI * 2).Bgra.AsSpan().SequenceEqual(a.Bgra).ShouldBeTrue(); // cached full turn
    }

    [Fact]
    public void Treat_and_laser_draw_inside_their_frames()
    {
        var t = ToySprites.Treat(10);
        t.Width.ShouldBe(10);
        (t.OpaqueBounds.Right - t.OpaqueBounds.Left).ShouldBeGreaterThan(5);
        var l = ToySprites.Laser(6);
        l.Width.ShouldBeGreaterThan(6);
        Alpha(l, l.Width / 2, l.Height / 2).ShouldBe((byte)255);
        // reddish core: premultiplied BGRA, red channel dominant
        var i = (l.Height / 2 * l.Width + l.Width / 2) * 4;
        l.Bgra[i + 2].ShouldBeGreaterThan(l.Bgra[i + 1]);
        l.Bgra[i + 2].ShouldBeGreaterThan(l.Bgra[i]);
    }

    private static byte Alpha(FrameBuffer f, int x, int y) => f.Bgra[(y * f.Width + x) * 4 + 3];
}

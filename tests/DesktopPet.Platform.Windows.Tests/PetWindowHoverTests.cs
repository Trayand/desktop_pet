using System.Runtime.InteropServices;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class PetWindowHoverTests
{
    private const uint WM_MOUSEMOVE = 0x0200, WM_MOUSELEAVE = 0x02A3;

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    [Fact]
    public void Enter_once_until_leave_then_rearmed()
    {
        using var w = PetWindow.Create();
        int enter = 0, leave = 0, moved = 0;
        w.MouseEntered += () => enter++;
        w.MouseLeft += () => leave++;
        w.MouseMoved += _ => moved++;
        SendMessage(w.Hwnd, WM_MOUSEMOVE, 0, 0);
        SendMessage(w.Hwnd, WM_MOUSEMOVE, 0, 0);
        enter.ShouldBe(1);
        moved.ShouldBe(2);
        SendMessage(w.Hwnd, WM_MOUSELEAVE, 0, 0);
        leave.ShouldBe(1);
        SendMessage(w.Hwnd, WM_MOUSEMOVE, 0, 0);
        enter.ShouldBe(2);
    }

    [Fact]
    public void Throwing_handler_is_swallowed()
    {
        using var w = PetWindow.Create();
        w.MouseEntered += () => throw new InvalidCastException("boom");
        Should.NotThrow(() => SendMessage(w.Hwnd, WM_MOUSEMOVE, 0, 0));
    }

    [Fact]
    public void Dispose_while_tracking_is_clean()
    {
        var w = PetWindow.Create();
        int n = 0;
        w.MouseEntered += () => n++;
        w.MouseLeft += () => n++;
        SendMessage(w.Hwnd, WM_MOUSEMOVE, 0, 0);
        w.Dispose();
        n.ShouldBe(1);
    }
}

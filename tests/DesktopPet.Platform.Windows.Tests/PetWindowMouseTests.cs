using System.Runtime.InteropServices;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>Head Engineer ruling: LeftButtonUp is raised exactly once per press, however the press ends.</summary>
public class PetWindowMouseTests
{
    private const uint WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, WM_CAPTURECHANGED = 0x0215;

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    private static (PetWindow w, int[] counts) Make()
    {
        var w = PetWindow.Create();
        var counts = new int[2]; // [0] down, [1] up
        w.LeftButtonDown += _ => counts[0]++;
        w.LeftButtonUp += _ => counts[1]++;
        return (w, counts);
    }

    [Fact]
    public void Down_then_Up_raises_Up_once_despite_ReleaseCapture()
    {
        var (w, c) = Make();
        using (w)
        {
            SendMessage(w.Hwnd, WM_LBUTTONDOWN, 1, 0);
            SendMessage(w.Hwnd, WM_LBUTTONUP, 0, 0);
            c[0].ShouldBe(1);
            c[1].ShouldBe(1);
        }
    }

    [Fact]
    public void CaptureChanged_while_pressed_releases_once_and_later_Up_is_ignored()
    {
        var (w, c) = Make();
        using (w)
        {
            SendMessage(w.Hwnd, WM_LBUTTONDOWN, 1, 0);
            SendMessage(w.Hwnd, WM_CAPTURECHANGED, 0, 0);
            SendMessage(w.Hwnd, WM_LBUTTONUP, 0, 0);
            c[1].ShouldBe(1);
        }
    }

    [Fact]
    public void CaptureChanged_without_press_does_nothing()
    {
        var (w, c) = Make();
        using (w)
        {
            SendMessage(w.Hwnd, WM_CAPTURECHANGED, 0, 0);
            c[1].ShouldBe(0);
        }
    }
}

using System.Runtime.InteropServices;
using System.Text;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class PetWindowStyleTests
{
    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;
    private const long WS_POPUP = 0x80000000L;
    private const long WS_CAPTION = 0x00C00000L;
    private const long WS_EX_LAYERED = 0x80000, WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80,
        WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000, WS_EX_TRANSPARENT = 0x20;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder sb, int max);

    [Fact]
    public void Create_HasRequiredStyles()
    {
        using var w = PetWindow.Create();
        w.Hwnd.ShouldNotBe((nint)0);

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
        sb.ToString().ShouldBe(PetWindow.ClassName);
        PetWindow.ClassName.ShouldBe("DesktopPet.PetWindow");
    }
}

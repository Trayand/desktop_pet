using System.Runtime.InteropServices;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class VirtualDesktopClientTests
{
    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(nint reserved, uint coInit);

    // Read-only tests: never switch or move desktops. Initialize COM on the test thread (Avalonia does this in the app).
    private static void InitCom() => CoInitializeEx(0, 0x2 /* COINIT_APARTMENTTHREADED */);

    [Fact]
    public void PetWindow_IsOnCurrentDesktop_OrNullWhenComUnavailable()
    {
        InitCom();
        using var w = PetWindow.Create();
        using var c = new VirtualDesktopClient();
        var r = c.IsOnCurrentDesktop(w.Hwnd);
        if (r is not null) r.Value.ShouldBeTrue();
    }

    [Fact]
    public void ZeroHandle_ReturnsNullOrFalse()
    {
        InitCom();
        using var c = new VirtualDesktopClient();
        c.IsOnCurrentDesktop(0).ShouldBeNull();
        c.TryGetDesktopId(0).ShouldBeNull();
        c.TryMoveToDesktopOf(0, 0).ShouldBeFalse();
        c.TryMoveToDesktopOf(1234, 0).ShouldBeFalse();
        c.TryMoveToDesktopOf(0, 1234).ShouldBeFalse();
    }

    [Fact]
    public void TryGetDesktopId_PetWindow_NonEmptyOrNull()
    {
        InitCom();
        using var w = PetWindow.Create();
        using var c = new VirtualDesktopClient();
        var id = c.TryGetDesktopId(w.Hwnd);
        if (id is not null) id.Value.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void Dispose_IsIdempotent_AndCallsAfterReturnNullOrFalse()
    {
        InitCom();
        using var w = PetWindow.Create();
        var c = new VirtualDesktopClient();
        c.Dispose();
        c.Dispose();
        c.IsOnCurrentDesktop(w.Hwnd).ShouldBeNull();
        c.TryGetDesktopId(w.Hwnd).ShouldBeNull();
        c.TryMoveToDesktopOf(w.Hwnd, w.Hwnd).ShouldBeFalse();
    }

    [Fact]
    public void NoComInitialized_DoesNotCrash()
    {
        // Fresh thread with no CoInitialize: construction must not throw; methods return null/false.
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                using var c = new VirtualDesktopClient();
                c.IsOnCurrentDesktop(0).ShouldBeNull();
                c.TryMoveToDesktopOf(0, 0).ShouldBeFalse();
            }
            catch (Exception e) { error = e; }
        });
        t.Start();
        t.Join();
        error.ShouldBeNull();
    }
}

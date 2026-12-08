using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>D-22: N pet windows on one thread, only one registers session and power notifications.</summary>
public class PetWindowMultiTests
{
    [Fact]
    public void ThreeWindows_HaveDistinctHwnds_AndDisposeInAnyOrder()
    {
        var a = PetWindow.Create(registerNotifications: true);
        var b = PetWindow.Create(registerNotifications: false);
        var c = PetWindow.Create(registerNotifications: false);
        new[] { a.Hwnd, b.Hwnd, c.Hwnd }.Distinct().Count().ShouldBe(3);
        b.Dispose();
        a.Dispose();
        c.Dispose();
    }

    [Fact]
    public void OnlyTheTrueWindow_ReportsNotifications()
    {
        using var a = PetWindow.Create(registerNotifications: true);
        using var b = PetWindow.Create(registerNotifications: false);
        using var c = PetWindow.Create(registerNotifications: false);
        a.NotificationsRequested.ShouldBeTrue();
        b.NotificationsRequested.ShouldBeFalse();
        c.NotificationsRequested.ShouldBeFalse();
    }

    [Fact]
    public void Create_WithNoArgument_StillRegisters()
    {
        using var w = PetWindow.Create();
        w.NotificationsRequested.ShouldBeTrue();
    }
}

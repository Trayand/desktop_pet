using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class ShellProbeTests
{
    [Fact]
    public void IsTrayWindowPresent_does_not_throw()
        => Should.NotThrow(() => ShellProbe.IsTrayWindowPresent());

    [Fact]
    public void ReadTaskbarState_is_consistent()
    {
        var s = ShellProbe.ReadTaskbarState();
        if (s.Known) s.AbeEdge.ShouldBeInRange(0, 3);
        else s.AbeEdge.ShouldBe(-1);
    }

    [Fact]
    public void FormatSnapshot_has_header_and_one_line_per_monitor()
    {
        var mons = new[]
        {
            new MonitorInfo(0, new PxRect(0, 0, 1920, 1080), new PxRect(0, 0, 1920, 1040), 96, true),
            new MonitorInfo(1, new PxRect(1920, 0, 3840, 1080), new PxRect(1920, 0, 3840, 1080), 144, false),
        };
        var text = ShellProbe.FormatSnapshot("startup", mons);
        var lines = text.Split(Environment.NewLine);
        lines.Length.ShouldBe(3);
        lines[0].ShouldContain("startup");
        lines[0].ShouldContain("AutoHide=");
        lines[0].ShouldContain("AbeEdge=");
        lines[0].ShouldContain("trayPresent=");
        foreach (var l in lines.Skip(1))
        {
            l.ShouldContain("rcMonitor=");
            l.ShouldContain("rcWork=");
            l.ShouldContain("dpi=");
        }
    }

    [Fact]
    public void FormatWindowProbe_has_tokens_in_order()
    {
        var line = ShellProbe.FormatWindowProbe("WindowsChanged", false, true, WindowShellKind.None, 0, false, "accepts");
        line.ShouldBe("reason=WindowsChanged petCloaked=false onCurrentDesktop=true fgShell=None fullscreen=0 hidden=false quns=accepts");
    }

    [Fact]
    public void FormatWindowProbe_renders_null_desktop_as_unknown_and_is_title_free()
    {
        var line = ShellProbe.FormatWindowProbe("DisplayChange", true, null, WindowShellKind.Taskbar, 2, true, "busy");
        line.ShouldContain("onCurrentDesktop=unknown");
        line.ShouldContain("petCloaked=true");
        line.ShouldContain("hidden=true");
        line.ShouldNotContain("\"");
        line.ShouldNotContain("\\");
        line.ShouldNotContain("/");
        line.ShouldNotContain("title");
    }

    [Theory]
    [InlineData(true, NotificationState.AcceptsNotifications, true)]
    [InlineData(false, NotificationState.AcceptsNotifications, false)]
    [InlineData(true, NotificationState.RunningD3dFullScreen, false)]
    [InlineData(false, NotificationState.Busy, true)]
    public void NotificationDisagreement_compares_rect_decision_with_state(bool rectHidden, NotificationState state, bool expected)
        => ShellProbe.NotificationDisagreement(rectHidden, state).ShouldBe(expected);

    [Fact]
    public void FormatSettingChange_names_workarea_and_prints_numbers_only()
    {
        var a = ShellProbe.FormatSettingChange(47, 0);
        a.ShouldContain("wParam=47");
        a.ShouldContain("SPI_SETWORKAREA");
        var b = ShellProbe.FormatSettingChange(9999, 12345);
        b.ShouldContain("wParam=9999");
        b.ShouldContain("lParam=12345");
        b.ShouldNotContain("SPI_");
    }
}

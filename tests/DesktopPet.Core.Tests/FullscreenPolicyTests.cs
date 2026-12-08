using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class FullscreenPolicyTests
{
    private static readonly PxRect M0 = new(0, 0, 1920, 1080);
    private static readonly PxRect M1 = new(1920, 0, 3840, 1080);

    private static MonitorInfo Mon(int i, PxRect b) => new(i, b, b, 96, i == 0);

    private static WindowFacts Win(PxRect r, WindowShellKind shell = WindowShellKind.None,
        bool visible = true, bool iconic = false, bool cloaked = false, bool topmost = false, long id = 1, bool clickThrough = false) =>
        new(id, r, r, visible, iconic, cloaked, false, topmost, shell, clickThrough);

    private static IReadOnlySet<int> Run(IReadOnlyList<MonitorInfo> mons, params WindowFacts[] z) =>
        FullscreenPolicy.FullscreenMonitors(mons, z);

    [Theory]
    [InlineData(0, 0, 1920, 1080, true)]
    [InlineData(1, 0, 1920, 1080, true)]
    [InlineData(-1, 0, 1920, 1080, true)]
    [InlineData(0, 1, 1920, 1080, true)]
    [InlineData(0, 0, 1921, 1080, true)]
    [InlineData(0, 0, 1920, 1079, true)]
    [InlineData(2, 0, 1920, 1080, false)]
    [InlineData(0, 2, 1920, 1080, false)]
    [InlineData(0, 0, 1918, 1080, false)]
    [InlineData(0, 0, 1920, 1078, false)]
    public void IsFullscreen_Tolerance(int l, int t, int r, int b, bool expected) =>
        FullscreenPolicy.IsFullscreen(new PxRect(l, t, r, b), M0).ShouldBe(expected);

    [Fact]
    public void FrontWindowEqualToMonitor_IsFullscreen() =>
        Run([Mon(0, M0)], Win(M0)).ShouldBe(new HashSet<int> { 0 });

    [Theory]
    [InlineData(WindowShellKind.Desktop)]
    [InlineData(WindowShellKind.Taskbar)]
    public void ShellWindowEqualToMonitor_IsNotFullscreen(WindowShellKind kind) =>
        Run([Mon(0, M0)], Win(M0, kind, id: 9), Win(new PxRect(0, 0, 1920, 1032), id: 2)).ShouldBeEmpty();

    [Fact]
    public void IconicCloakedInvisible_AreIgnored()
    {
        var behind = Win(new PxRect(0, 0, 1920, 1032), id: 5);
        Run([Mon(0, M0)], Win(M0, iconic: true), behind).ShouldBeEmpty();
        Run([Mon(0, M0)], Win(M0, cloaked: true), behind).ShouldBeEmpty();
        Run([Mon(0, M0)], Win(M0, visible: false), behind).ShouldBeEmpty();
    }

    [Fact]
    public void SmallTopmostWidgetInFrontOfGame_GameDecides() =>
        Run([Mon(0, M0)], Win(new PxRect(100, 100, 400, 300), topmost: true, id: 7), Win(M0, id: 8))
            .ShouldBe(new HashSet<int> { 0 });

    [Fact]
    public void LargeNonFullscreenInFrontOfFullscreen_NotFullscreen() =>
        Run([Mon(0, M0)], Win(new PxRect(0, 0, 1920, 1032), id: 7), Win(M0, id: 8)).ShouldBeEmpty();

    [Fact]
    public void TwoMonitors_OnlyTheFullscreenOneReported()
    {
        var set = Run([Mon(0, M0), Mon(1, M1)], Win(M1));
        set.ShouldBe(new HashSet<int> { 1 });
        FullscreenPolicy.ShouldHide(set, 0).ShouldBeFalse();
        FullscreenPolicy.ShouldHide(set, 1).ShouldBeTrue();
    }

    [Fact]
    public void ShouldHide_Scopes()
    {
        var set = new HashSet<int> { 1 };
        FullscreenPolicy.ShouldHide(set, 0, FullscreenScope.ThisMonitor).ShouldBeFalse();
        FullscreenPolicy.ShouldHide(set, 1, FullscreenScope.ThisMonitor).ShouldBeTrue();
        FullscreenPolicy.ShouldHide(set, 0, FullscreenScope.AllMonitors).ShouldBeTrue();
        FullscreenPolicy.ShouldHide(new HashSet<int>(), 0, FullscreenScope.AllMonitors).ShouldBeFalse();
    }

    [Fact]
    public void ClickThroughOverlayAlone_IsNotFullscreen() =>
        Run([Mon(0, M0)], Win(new PxRect(0, 0, 1919, 1080), topmost: true, clickThrough: true)).ShouldBeEmpty();

    [Fact]
    public void OpaqueMonitorSizedWindow_IsFullscreen() =>
        Run([Mon(0, M0)], Win(new PxRect(0, 0, 1919, 1080))).ShouldBe(new HashSet<int> { 0 });

    [Fact]
    public void OverlayOnTopOfOpaqueFullscreenApp_StillFullscreen() =>
        Run([Mon(0, M0)], Win(new PxRect(0, 0, 1919, 1080), topmost: true, clickThrough: true, id: 3), Win(M0, id: 4))
            .ShouldBe(new HashSet<int> { 0 });

    [Fact]
    public void OverlayAloneOnOneMonitor_HidesNeitherMonitor()
    {
        var set = Run([Mon(0, M0), Mon(1, M1)], Win(new PxRect(0, 0, 1919, 1080), clickThrough: true));
        set.ShouldBeEmpty();
        FullscreenPolicy.ShouldHide(set, 1, FullscreenScope.AllMonitors).ShouldBeFalse();
    }

    [Fact]
    public void EmptyInputs_ReturnEmpty()
    {
        Run([Mon(0, M0)]).ShouldBeEmpty();
        Run([], Win(M0)).ShouldBeEmpty();
    }
}

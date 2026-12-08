using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class WindowSurfaceFilterTests
{
    private static readonly PxRect R = new(100, 300, 900, 700);

    private static WindowFacts F(PxRect? frame = null, bool visible = true, bool iconic = false, bool cloaked = false,
        bool tool = false, WindowShellKind shell = WindowShellKind.None) =>
        new(1, frame ?? R, frame ?? R, visible, iconic, cloaked, tool, false, shell);

    [Theory]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    [InlineData("progman")]
    public void Desktop_classes(string c) => ShellClasses.Classify(c).ShouldBe(WindowShellKind.Desktop);

    [Theory]
    [InlineData("Shell_TrayWnd")]
    [InlineData("Shell_SecondaryTrayWnd")]
    [InlineData("NotifyIconOverflowWindow")]
    [InlineData("shell_traywnd")]
    public void Taskbar_classes(string c) => ShellClasses.Classify(c).ShouldBe(WindowShellKind.Taskbar);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Chrome_WidgetWin_1")]
    public void Other_classes(string? c) => ShellClasses.Classify(c).ShouldBe(WindowShellKind.None);

    [Fact]
    public void Ordinary_window_is_occluder_and_candidate()
    {
        WindowSurfaceFilter.IsOccluder(F()).ShouldBeTrue();
        WindowSurfaceFilter.IsFloorCandidate(F()).ShouldBeTrue();
    }

    [Fact]
    public void Taskbar_and_tool_occlude_but_are_not_candidates()
    {
        var t = F(shell: WindowShellKind.Taskbar);
        WindowSurfaceFilter.IsOccluder(t).ShouldBeTrue();
        WindowSurfaceFilter.IsFloorCandidate(t).ShouldBeFalse();
        var tw = F(tool: true);
        WindowSurfaceFilter.IsOccluder(tw).ShouldBeTrue();
        WindowSurfaceFilter.IsFloorCandidate(tw).ShouldBeFalse();
    }

    [Fact]
    public void Hidden_states_are_not_occluders()
    {
        WindowSurfaceFilter.IsOccluder(F(iconic: true)).ShouldBeFalse();
        WindowSurfaceFilter.IsOccluder(F(cloaked: true)).ShouldBeFalse();
        WindowSurfaceFilter.IsOccluder(F(visible: false)).ShouldBeFalse();
        WindowSurfaceFilter.IsOccluder(F(shell: WindowShellKind.Desktop)).ShouldBeFalse();
    }

    [Fact]
    public void Invalid_rects_are_rejected()
    {
        WindowSurfaceFilter.IsOccluder(F(new PxRect(10, 10, 10, 50))).ShouldBeFalse();
        WindowSurfaceFilter.IsOccluder(F(new PxRect(10, 10, 50, 10))).ShouldBeFalse();
        WindowSurfaceFilter.IsOccluder(F(new PxRect(10, 10, 5, 50))).ShouldBeFalse();
        WindowSurfaceFilter.IsOccluder(F(new PxRect(-100001, 0, 50, 50))).ShouldBeFalse();
        WindowSurfaceFilter.IsOccluder(F(new PxRect(0, 0, 100001, 50))).ShouldBeFalse();
        WindowSurfaceFilter.IsOccluder(F(new PxRect(0, -100001, 50, 50))).ShouldBeFalse();
        WindowSurfaceFilter.IsOccluder(F(new PxRect(0, 0, 50, 100001))).ShouldBeFalse();
    }
}

using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0010: pins the right-click name bubble wiring in source text.</summary>
public sealed class RightClickNameGuardTests
{
    private static string Src(string rel)
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "DesktopPet.sln")) && !File.Exists(Path.Combine(dir, "DesktopPet.slnx"))) dir = Path.GetDirectoryName(dir);
        return File.ReadAllText(Path.Combine(dir!, rel));
    }

    [Fact]
    public void Right_button_up_takes_no_capture_and_raises_only_the_event()
    {
        var w = Src("src/DesktopPet.Platform.Windows/PetWindow.cs");
        var i = w.IndexOf("case PInvoke.WM_RBUTTONUP:", StringComparison.Ordinal);
        i.ShouldBeGreaterThanOrEqualTo(0);
        var body = w.Substring(i, 200);
        body.ShouldContain("Safe(r.RightButtonUp)");
        body.ShouldNotContain("SetCapture");
        body.ShouldNotContain("_pressed");
    }

    [Fact]
    public void Name_bubble_is_gated_and_never_logged()
    {
        var c = Src("src/DesktopPet.App/PetController.cs");
        var i = c.IndexOf("private bool ShowNameBubble(", StringComparison.Ordinal);
        i.ShouldBeGreaterThanOrEqualTo(0);
        var body = c.Substring(i, 900);
        body.ShouldContain("p._vis.IsHidden");
        body.ShouldContain("_pause.IsPaused");
        body.ShouldContain("_fsMonitors.Count > 0");
        body.ShouldNotContain("_bubblesOn");
        body.ShouldNotContain("LocalLog");
        var e = Src("src/DesktopPet.Platform.Windows/EffectsHost.cs");
        var j = e.IndexOf("public bool TryNameBubble(", StringComparison.Ordinal);
        var eb = e.Substring(j, 1000);
        eb.ShouldContain("Name bubble failed");
        eb.ShouldNotContain("name)"); // the failure log text never includes the name
    }
}

using System.Text.RegularExpressions;
using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// FirstRunWindow.axaml.cs looks each bullet up by name (Bullet1..BulletN). If FirstRunCopy gains a bullet and the AXAML
/// does not, the window throws before its handlers are wired (seen in Phase 8 with Bullet6 and Phase 10 with Bullet7).
/// This guard pins that every bullet in the copy has a matching control, and that the control names are consecutive.
/// </summary>
public class FirstRunBulletControlsGuardTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    [Fact]
    public void Every_first_run_bullet_has_a_named_control_in_the_window()
    {
        var axaml = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.App", "FirstRunWindow.axaml"));
        var names = Regex.Matches(axaml, "x:Name=\"Bullet(\\d+)\"")
            .Select(m => int.Parse(m.Groups[1].Value))
            .OrderBy(n => n)
            .ToArray();

        names.ShouldBe(Enumerable.Range(1, FirstRunCopy.Bullets("Ctrl+Alt+Shift+P").Count).ToArray(),
            "FirstRunWindow.axaml must declare Bullet1..Bullet<N> for exactly the bullets in FirstRunCopy");
    }
}

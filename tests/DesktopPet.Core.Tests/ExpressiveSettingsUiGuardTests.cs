using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 09-13 source guards (D-03, D-28): exactly one "Expressive animations" checkbox applied live through Apply(...),
/// schema unchanged, and only PetController references the setting (09-10 wired it and replaced the old absence assertion for
/// PetController.cs; ExpressionWiringGuardTests now asserts its presence). SettingsHost, ISettingsHost and App.axaml.cs stay free of it.
/// Token presence only.
/// </summary>
public class ExpressiveSettingsUiGuardTests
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

    private static string Src(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { FindRepoRoot() }.Concat(parts).ToArray()));

    private static string Axaml() => Src("src", "DesktopPet.App", "SettingsWindow.axaml");
    private static string Code() => Src("src", "DesktopPet.App", "SettingsWindow.axaml.cs");

    [Fact]
    public void Axaml_has_exactly_one_labelled_checkbox()
    {
        var a = Axaml();
        Regex.Matches(a, "x:Name=\"ExpressiveCheck\"").Count.ShouldBe(1);
        Regex.Matches(a, "Content=\"Expressive animations\"").Count.ShouldBe(1);
        Regex.Matches(a, "AutomationProperties.Name=\"Expressive animations\"").Count.ShouldBe(1);
        Regex.Matches(a, "<CheckBox x:Name=\"ExpressiveCheck\"").Count.ShouldBe(1);
        Regex.Matches(a, "Expressive", RegexOptions.None).Count.ShouldBe(3); // x:Name + Content + AutomationProperties.Name, no second control
    }

    [Fact]
    public void Checkbox_sits_in_the_appearance_group()
    {
        var a = Axaml();
        var appearance = a.IndexOf("Text=\"Appearance\"", StringComparison.Ordinal);
        var sound = a.IndexOf("Text=\"Sound\"", StringComparison.Ordinal);
        var box = a.IndexOf("x:Name=\"ExpressiveCheck\"", StringComparison.Ordinal);
        appearance.ShouldBeGreaterThanOrEqualTo(0);
        box.ShouldBeGreaterThan(appearance);
        box.ShouldBeLessThan(sound);
    }

    [Fact]
    public void Code_behind_applies_live_and_loads_the_value()
    {
        var c = Code();
        c.ShouldContain("FindControl<CheckBox>(\"ExpressiveCheck\")");
        c.ShouldContain("Apply(s => s with { ExpressiveAnimations = _expressive.IsChecked == true })");
        c.ShouldContain("_expressive.IsChecked = c.ExpressiveAnimations;");
    }

    [Fact]
    public void Schema_stays_2()
    {
        Src("src", "DesktopPet.Core", "Persistence", "AppSettingsFile.cs")
            .ShouldContain("public const int CurrentSchema = 2;");
    }

    [Theory]
    [InlineData("SettingsHost.cs")]
    [InlineData("ISettingsHost.cs")]
    [InlineData("App.axaml.cs")]
    public void Host_files_do_not_reference_the_setting(string file)
    {
        var root = Path.Combine(FindRepoRoot(), "src");
        var hits = Directory.GetFiles(root, file, SearchOption.AllDirectories);
        hits.ShouldNotBeEmpty();
        foreach (var h in hits)
            File.ReadAllText(h).ShouldNotContain("ExpressiveAnimations");
    }
}

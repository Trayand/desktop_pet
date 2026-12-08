using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 10-06 source guards (D-13, D-24): the Playful group sits after Appearance and before Sound with the locked copy,
/// the four switches apply live and reload in Refresh(), and the host files never reference the new setting names.
/// Token presence only.
/// </summary>
public class PlayfulSettingsUiGuardTests
{
    private static readonly (string Name, string Label, string Status, string Setting)[] Rows =
    {
        ("PlayfulDodgeSwitch", "Playful dodge", "Now and then I dash off when you click. The next click always works.", "PlayfulDodge"),
        ("ReactTimeOfDaySwitch", "React to time of day", "I say good morning at 6:00 and get sleepy at 22:00.", "ReactTimeOfDay"),
        ("ReactBatterySwitch", "React to battery", "I mention it once when your battery drops to 20% or less.", "ReactBattery"),
        ("ReactWindowsSwitch", "React to open windows", "I perk up when several windows open at once. I never read their names.", "ReactWindows"),
    };

    private const string GroupStatus = "I stay quiet during full-screen apps and quiet time.";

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
    public void Playful_heading_sits_between_appearance_expressive_and_sound()
    {
        var a = Axaml();
        Regex.Matches(a, "Text=\"Playful\"").Count.ShouldBe(1);
        var heading = a.IndexOf("Text=\"Playful\"", StringComparison.Ordinal);
        var expressive = a.IndexOf("x:Name=\"ExpressiveCheck\"", StringComparison.Ordinal);
        var sound = a.IndexOf("Text=\"Sound\"", StringComparison.Ordinal);
        heading.ShouldBeGreaterThan(expressive);
        heading.ShouldBeLessThan(sound);
    }

    [Fact]
    public void Four_switches_exist_in_order_with_matching_content_and_automation_name()
    {
        var a = Axaml();
        Regex.Matches(a, "<ToggleSwitch x:Name=\"(PlayfulDodge|ReactTimeOfDay|ReactBattery|ReactWindows)Switch\"").Count.ShouldBe(4);
        var last = a.IndexOf("Text=\"Playful\"", StringComparison.Ordinal);
        foreach (var r in Rows)
        {
            var tag = $"<ToggleSwitch x:Name=\"{r.Name}\" Content=\"{r.Label}\" AutomationProperties.Name=\"{r.Label}\" />";
            Regex.Matches(a, Regex.Escape(tag)).Count.ShouldBe(1);
            var idx = a.IndexOf(tag, StringComparison.Ordinal);
            idx.ShouldBeGreaterThan(last);
            last = idx;
        }
        last.ShouldBeLessThan(a.IndexOf("Text=\"Sound\"", StringComparison.Ordinal));
    }

    [Fact]
    public void Group_status_sentence_appears_once_verbatim()
    {
        Regex.Matches(Axaml(), Regex.Escape($"Text=\"{GroupStatus}\"")).Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Row_status_sentence_appears_once_directly_below_its_switch(int i)
    {
        var a = Axaml();
        var r = Rows[i];
        var status = $"<TextBlock Text=\"{r.Status}\" TextWrapping=\"Wrap\"";
        Regex.Matches(a, Regex.Escape($"Text=\"{r.Status}\"")).Count.ShouldBe(1);
        var sw = a.IndexOf($"x:Name=\"{r.Name}\"", StringComparison.Ordinal);
        var st = a.IndexOf(status, StringComparison.Ordinal);
        st.ShouldBeGreaterThan(sw);
        // nothing but the switch tag end and whitespace between the switch and its status line
        var between = a.Substring(sw, st - sw);
        between.Count(c => c == '<').ShouldBe(0);
    }

    [Fact]
    public void Code_behind_applies_live_and_loads_the_values()
    {
        var c = Code();
        foreach (var r in Rows)
        {
            c.ShouldContain($"FindControl<ToggleSwitch>(\"{r.Name}\")");
            c.ShouldContain($"Apply(s => s with {{ {r.Setting} = ");
            c.ShouldContain($".IsChecked = c.{r.Setting};");
        }
    }

    [Fact]
    public void New_strings_add_no_expressive_token_and_no_switch_is_preselected()
    {
        var a = Axaml();
        Regex.Matches(a, "Expressive").Count.ShouldBe(3);
        a.ShouldNotContain("IsChecked=\"True\"");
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
    public void Host_files_do_not_reference_the_new_setting_names(string file)
    {
        var root = Path.Combine(FindRepoRoot(), "src");
        var hits = Directory.GetFiles(root, file, SearchOption.AllDirectories);
        hits.ShouldNotBeEmpty();
        foreach (var h in hits)
        {
            var text = File.ReadAllText(h);
            foreach (var r in Rows) text.ShouldNotContain(r.Setting);
        }
    }
}

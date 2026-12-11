using System.Text.Json;
using System.Text.RegularExpressions;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// "React to how you work": the setting (on by default, lenient on read), its Settings checkbox under Expressive animations,
/// and source guards: it reuses the existing idle reading (no new probe, timer, hook or environment read), reads no title or
/// program name, and logs fixed words only.
/// </summary>
public class WorkWatchGuardTests
{
    private static AppSettingsFile Load(string json) => JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile)!;

    [Fact]
    public void Setting_is_on_by_default_and_when_missing()
    {
        AppSettingsFile.Defaults.ReactToWork.ShouldBeTrue();
        Load("{\"schemaVersion\":2}").ReactToWork.ShouldBeTrue();
        SettingsMigration.Normalize(Load("{\"schemaVersion\":1}")).ReactToWork.ShouldBeTrue();
    }

    [Theory]
    [InlineData("\"yes\"")]
    [InlineData("1")]
    [InlineData("null")]
    [InlineData("{\"a\":[1,2]}")]
    [InlineData("[false]")]
    public void An_unknown_value_reads_as_on_and_the_rest_of_the_file_still_loads(string value)
    {
        var f = Load("{\"schemaVersion\":2,\"reactToWork\":" + value + ",\"chase\":false}");
        f.ReactToWork.ShouldBeTrue();
        f.Chase.ShouldBeFalse();
    }

    [Fact]
    public void Off_round_trips_as_a_plain_camelCase_bool()
    {
        var f = Load("{\"schemaVersion\":2,\"reactToWork\":false}");
        f.ReactToWork.ShouldBeFalse();
        SettingsMigration.Normalize(f).ReactToWork.ShouldBeFalse();
        var json = JsonSerializer.Serialize(f, DesktopPetJsonContext.Default.AppSettingsFile);
        Regex.IsMatch(json, "\"reactToWork\":\\s*false").ShouldBeTrue();
        Load(json).ReactToWork.ShouldBeFalse();
        Load(JsonSerializer.Serialize(AppSettingsFile.Defaults, DesktopPetJsonContext.Default.AppSettingsFile)).ReactToWork.ShouldBeTrue();
    }

    private static string Src(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { PetSources.FindRepoRoot() }.Concat(parts).ToArray()));

    [Fact]
    public void Checkbox_sits_inside_the_expressive_group_and_adds_no_expressive_token()
    {
        var a = Src("src", "DesktopPet.App", "SettingsWindow.axaml");
        Regex.Matches(a, "x:Name=\"WorkWatchCheck\"").Count.ShouldBe(1);
        a.ShouldContain("<CheckBox x:Name=\"WorkWatchCheck\" Content=\"React to how you work\" AutomationProperties.Name=\"React to how you work\" />");
        var expressive = a.IndexOf("x:Name=\"ExpressiveCheck\"", StringComparison.Ordinal);
        var box = a.IndexOf("x:Name=\"WorkWatchCheck\"", StringComparison.Ordinal);
        var playful = a.IndexOf("Text=\"Playful\"", StringComparison.Ordinal);
        box.ShouldBeGreaterThan(expressive);
        box.ShouldBeLessThan(playful);
        Regex.Matches(a, "Expressive").Count.ShouldBe(3);
    }

    [Fact]
    public void Checkbox_applies_live_loads_the_value_and_is_greyed_while_expressive_is_off()
    {
        var c = Src("src", "DesktopPet.App", "SettingsWindow.axaml.cs");
        c.ShouldContain("FindControl<CheckBox>(\"WorkWatchCheck\")");
        c.ShouldContain("Apply(s => s with { ReactToWork = _workWatch.IsChecked == true })");
        c.ShouldContain("_workWatch.IsChecked = c.ReactToWork;");
        c.ShouldContain("_workWatch.IsEnabled = c.ExpressiveAnimations;");
        c.ShouldContain("_workWatch.IsEnabled = _expressive.IsChecked == true");
    }

    private static string Wiring() => Src("src", "DesktopPet.App", "PetController.WorkWatch.cs");

    private static IEnumerable<string> CoreFiles() =>
        Directory.EnumerateFiles(Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.Core", "Work"), "*.cs")
            .Append(Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.Core", "PetAgent.WorkWatch.cs"));

    [Fact]
    public void Wiring_adds_no_probe_timer_hook_or_environment_read()
    {
        var w = Wiring();
        foreach (var banned in new[]
                 {
                     "IdleProbe.", "GetLastInputInfo", "DispatcherTimer", "new Timer", "System.Threading.Timer", "SetWindowsHookEx",
                     "RegisterRawInputDevices", "Environment.GetEnvironmentVariable", "DateTimeOffset.Now", "DateTime.Now", "Task.",
                 })
            w.Contains(banned, StringComparison.Ordinal).ShouldBeFalse(banned);
        // The one sample feed is the existing poll's own idle reading.
        var poll = Src("src", "DesktopPet.App", "PetInstance.Feel.cs");
        poll.ShouldContain("_host.HostNoteWorkSample(now, idle);");
        Regex.Matches(PetSources.Controller(), "HostNoteWorkSample\\(").Count.ShouldBe(2); // the definition and the one call
    }

    [Fact]
    public void Nothing_reads_titles_or_program_names_and_nothing_is_logged()
    {
        foreach (var text in CoreFiles().Select(File.ReadAllText).Append(Wiring()))
        {
            ReactionPrivacyGuardTests.Scan(text).ShouldBeEmpty();
            text.Contains("Title", StringComparison.Ordinal).ShouldBeFalse();
            text.Contains("ClassName", StringComparison.Ordinal).ShouldBeFalse();
            text.Contains("LocalLog", StringComparison.Ordinal).ShouldBeFalse(); // PRIVACY.md: nothing new is stored or logged
        }
    }

    [Fact]
    public void Core_logic_is_pure()
    {
        foreach (var f in CoreFiles())
        {
            var text = File.ReadAllText(f);
            foreach (var banned in new[] { "DllImport", "LibraryImport", "Avalonia", "LocalLog", "DateTime", "Stopwatch", "Environment.", "File." })
                text.Contains(banned, StringComparison.Ordinal).ShouldBeFalse(f + ": " + banned);
        }
    }

    [Fact]
    public void Expressive_off_or_setting_off_gates_everything_in_the_controller()
    {
        var w = Wiring();
        w.ShouldContain("private bool WorkGatesOn => _workOn && _pets.Count > 0 && Primary._expr.Enabled;");
        w.ShouldContain("var gates = new WorkGates(WorkGatesOn, _activityLevel);");
        w.ShouldContain("if (!gates.On) return;");
        // ApplySettings feeds it after Expressive is applied.
        var c = PetSources.Controller();
        c.IndexOf("ApplyWorkWatch(s);", StringComparison.Ordinal).ShouldBeGreaterThan(c.IndexOf("_expr.SetEnabled(s.ExpressiveAnimations);", StringComparison.Ordinal));
    }
}

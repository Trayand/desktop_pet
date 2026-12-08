using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 07-18 source guards (T-07-87): the settings prank toggles keep the D-10 "Not available yet" note per kind, take
/// labels from PrankCopy, and change flags only through PrankToggleFlow results. Token presence only.
/// </summary>
public class PrankSettingsUiGuardTests
{
    private static readonly string[] AxamlNames =
    {
        "IconPranks", "CursorPranks", "WindowPranks", "IconPrankStatus", "CursorPrankStatus", "WindowPrankStatus",
        "IconPrankNote", "CursorPrankNote", "WindowPrankNote",
    };

    private static readonly string[] CodeRequired =
    {
        "PrankToggleFlow.Begin", "PrankToggleFlow.CompleteConsent", "PrankConsentWindow", "PrankStatus(",
        "PrankToggleAvailable(", "PrankCopy.Label", "IsVisible = !available",
    };

    private static readonly string[] HardLabels =
    {
        "Move desktop icons", "Grab the cursor briefly", "Nudge windows",
    };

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

    private static string App(string file) => File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.App", file));

    internal static List<string> Violations(string axaml, string code)
    {
        var v = new List<string>();
        foreach (var n in AxamlNames)
            if (!axaml.Contains($"x:Name=\"{n}\"", StringComparison.Ordinal)) v.Add("axaml missing " + n);
        if (Regex.Matches(axaml, "Not available yet").Count < 3) v.Add("axaml needs 3 'Not available yet' notes");
        foreach (var l in HardLabels)
            if (axaml.Contains(l, StringComparison.Ordinal) || code.Contains(l, StringComparison.Ordinal)) v.Add("hard-coded label " + l);
        foreach (var t in CodeRequired)
            if (!code.Contains(t, StringComparison.Ordinal)) v.Add("code missing " + t);
        if (Regex.IsMatch(code, @"\b(Icons|Cursor|Windows)\s*=\s*true\b")) v.Add("direct flag assignment");
        if (code.Contains("PrankVerification", StringComparison.Ordinal)) v.Add("code names PrankVerification");
        return v;
    }

    [Fact]
    public void Real_sources_have_no_violations() =>
        Violations(App("SettingsWindow.axaml"), App("SettingsWindow.axaml.cs")).ShouldBeEmpty();

    [Fact]
    public void Axaml_keeps_not_available_note_for_every_kind()
    {
        var axaml = App("SettingsWindow.axaml");
        Regex.Matches(axaml, "Not available yet").Count.ShouldBeGreaterThanOrEqualTo(3);
        foreach (var n in new[] { "IconPrankNote", "CursorPrankNote", "WindowPrankNote" })
            axaml.ShouldContain($"x:Name=\"{n}\"");
    }

    [Fact]
    public void Note_visibility_is_driven_by_availability() =>
        App("SettingsWindow.axaml.cs").ShouldContain("IsVisible = !available");

    [Fact]
    public void Labels_come_from_PrankCopy_not_literals()
    {
        var code = App("SettingsWindow.axaml.cs");
        var axaml = App("SettingsWindow.axaml");
        foreach (var l in HardLabels)
        {
            code.ShouldNotContain(l);
            axaml.ShouldNotContain(l);
        }
        code.ShouldContain("PrankCopy.Label");
    }

    [Fact]
    public void Flags_change_only_through_the_flow()
    {
        var code = App("SettingsWindow.axaml.cs");
        code.ShouldContain("PrankToggleFlow.Begin");
        code.ShouldContain("PrankToggleFlow.CompleteConsent");
        Regex.IsMatch(code, @"\b(Icons|Cursor|Windows)\s*=\s*true\b").ShouldBeFalse();
        code.ShouldNotContain("PrankVerification");
    }

    [Fact]
    public void Consent_window_uses_PrankCopy_strings_and_defaults_to_not_now()
    {
        var code = App("PrankConsentWindow.axaml.cs");
        var axaml = App("PrankConsentWindow.axaml");
        code.ShouldContain("PrankCopy.TurnOn");
        code.ShouldContain("PrankCopy.NotNow");
        code.ShouldContain("PrankCopy.ConsentBullets");
        axaml.ShouldNotContain("Turn on");
        axaml.ShouldNotContain("Not now");
        axaml.ShouldContain("ShowInTaskbar=\"False\"");
        axaml.ShouldMatch("NotNowButton[^>]*IsCancel=\"True\"");
    }

    [Fact]
    public void Helper_flags_synthetic_bad_inputs()
    {
        var good = string.Join(" ", AxamlNames.Select(n => $"x:Name=\"{n}\"")) + " Not available yet Not available yet Not available yet";
        var code = string.Join(" ", CodeRequired);
        Violations(good, code).ShouldBeEmpty();
        Violations(good.Replace("Not available yet", "x"), code).ShouldContain("axaml needs 3 'Not available yet' notes");
        Violations(good, code + " Icons = true").ShouldContain("direct flag assignment");
        Violations(good, code + " Move desktop icons").ShouldContain("hard-coded label Move desktop icons");
        Violations(good, code + " PrankVerification").ShouldContain("code names PrankVerification");
        Violations(good, "").Count.ShouldBeGreaterThan(0);
    }
}

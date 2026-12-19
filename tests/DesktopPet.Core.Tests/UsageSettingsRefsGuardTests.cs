using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Every "Settings, X" (or "Settings &gt; X", or "Settings (X)") in the usage guide must name a tab of the Settings window.
/// A group inside a tab does not count: write the tab first ("Settings, Look, Appearance").
/// Two exact exceptions: "Settings &gt; Apps" is the Windows Settings app, and "Settings, **Test sound**"
/// is a sentence about that button (the Sounds section), not a path to it.
/// </summary>
public class UsageSettingsRefsGuardTests
{
    private static string Read(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) dir = dir.Parent;
        dir.ShouldNotBeNull();
        return File.ReadAllText(Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray()));
    }

    [Fact]
    public void Every_settings_reference_in_the_usage_guide_names_a_tab()
    {
        var tabs = Regex.Matches(Read("src", "DesktopPet.App", "SettingsWindow.axaml"), "<TabItem\\s+Header=\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value).ToArray();
        tabs.ShouldNotBeEmpty();

        var usage = Read("docs", "USAGE.md");

        // A capital letter marks a name; "open Settings, press Refresh" is ordinary prose.
        var refs = Regex.Matches(usage, @"Settings(?<sep>,\s+|\s*>\s+|\s*\()(?:\*\*)?(?<name>\p{Lu}\w*)");
        refs.ShouldNotBeEmpty();

        refs.Where(m => !(m.Groups["sep"].Value.Contains('>') && m.Groups["name"].Value == "Apps"))
            .Where(m => !usage.AsSpan(m.Index).StartsWith("Settings, **Test sound**"))
            .Where(m => !tabs.Contains(m.Groups["name"].Value))
            .Select(m => m.Value)
            .ShouldBeEmpty();
    }
}

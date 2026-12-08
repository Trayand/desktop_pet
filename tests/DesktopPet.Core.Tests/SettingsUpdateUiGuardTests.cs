using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 08-07 source guards (T-08-30/31/33): the logs path is fixed, legacy autostart members are gone,
/// the Settings update row is wired, and AutostartLayoutVerified is untouched. Token presence only.
/// </summary>
public class SettingsUpdateUiGuardTests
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

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { FindRepoRoot() }.Concat(parts).ToArray()));

    private static string StripComments(string s) =>
        string.Join('\n', s.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));

    private static string Host() => Read("src", "DesktopPet.App", "SettingsHost.cs");

    private static string Region(string s, string start)
    {
        var a = s.IndexOf(start, StringComparison.Ordinal);
        a.ShouldBeGreaterThanOrEqualTo(0);
        var b = s.IndexOf("\n    }", a, StringComparison.Ordinal);
        b.ShouldBeGreaterThan(a);
        return s.Substring(a, b - a);
    }

    [Fact]
    public void LogsFolder_is_fixed_DataRoot_logs()
    {
        var s = Host();
        s.ShouldContain("LogsFolder => Path.Combine(AppPaths.DataRoot, \"logs\")");
    }

    [Fact]
    public void OpenLogsFolder_takes_no_parameter_and_reads_no_setting_or_environment()
    {
        var s = Host();
        s.ShouldContain("public void OpenLogsFolder()");
        var body = Region(s, "public void OpenLogsFolder()");
        body.ShouldContain("LogsFolder");
        body.ShouldContain("ArgumentList.Add(folder)");
        body.ShouldContain("UseShellExecute = false");
        body.ShouldNotContain("Environment.");
        body.ShouldNotContain("Session");
        body.ShouldNotContain("Current");
        Read("src", "DesktopPet.App", "ISettingsHost.cs").ShouldContain("void OpenLogsFolder();");
    }

    [Fact]
    public void Legacy_update_exe_members_are_gone_from_the_host_and_window()
    {
        foreach (var file in new[] { Host(), Read("src", "DesktopPet.App", "SettingsWindow.axaml.cs") })
        {
            var code = StripComments(file);
            code.ShouldNotContain("TryResolveUpdateExe");
            code.ShouldNotContain("AutostartCommand.Build(");
        }
        Host().ShouldContain("AutostartCommand.TryResolveCurrentExe");
        Host().ShouldContain("AutostartCommand.BuildCurrentExe");
    }

    [Fact]
    public void AutostartCommand_has_no_processStart_outside_comments()
    {
        var code = StripComments(Read("src", "DesktopPet.Core", "Settings", "AutostartCommand.cs"));
        code.ShouldNotContain("--processStart");
        code.ShouldNotContain("TryResolveUpdateExe");
        Read("tests", "DesktopPet.Core.Tests", "AutostartCommandTests.cs").ShouldNotContain("TryResolveUpdateExe");
    }

    [Fact]
    public void AutostartLayoutVerified_is_true_only_on_UNINSTALL_PROBE_PASS_evidence()
    {
        // 08-11 D-15: flipped because 08-PROBE-RESULTS.md says UNINSTALL_PROBE: PASS. If that line is ever not PASS, this must go back to false.
        // The evidence file is maintainer-only and not in the public repository; without it there is nothing to check against.
        string evidence;
        try { evidence = Read(".planning", "phases", "08-distribution-release-hardening", "08-PROBE-RESULTS.md"); }
        catch (DirectoryNotFoundException) { Assert.Skip("maintainer-only probe evidence is not present"); return; }
        evidence.ShouldContain("UNINSTALL_PROBE: PASS");
        Regex.IsMatch(Host(), @"AutostartLayoutVerified\s*=\s*true\s*;").ShouldBeTrue();
    }

    [Fact]
    public void Host_takes_an_optional_IUpdateControl_last()
    {
        Host().ShouldContain("IUpdateControl? updates = null");
    }

    [Fact]
    public void Settings_window_wires_the_update_row_and_logs_button()
    {
        var xaml = Read("src", "DesktopPet.App", "SettingsWindow.axaml");
        xaml.ShouldContain("AutoUpdateCheck");
        xaml.ShouldContain("CheckNowButton");
        xaml.ShouldContain("OpenLogsButton");
        xaml.ShouldContain("UpdateStatusText");
        var cs = Read("src", "DesktopPet.App", "SettingsWindow.axaml.cs");
        cs.ShouldContain("OpenLogsFolder()");
        cs.ShouldContain("AutoUpdate = ");
        cs.ShouldContain("UpdateStatusChanged +=");
        cs.ShouldContain("UpdateStatusChanged -=");
        cs.ShouldContain("host.CheckNow()");
        cs.ShouldNotContain("http");
    }
}

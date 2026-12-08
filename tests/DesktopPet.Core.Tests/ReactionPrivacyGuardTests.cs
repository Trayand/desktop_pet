using System.Reflection;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 10-10 privacy guards (D-09, D-27, T-10-10-01/02): no window title, process name, notification content or battery
/// number is read, logged or stored by the reaction code. The bare token "Notification" is NOT forbidden because
/// NotificationStateProbe is legitimate (it returns an enum only).
/// </summary>
public class ReactionPrivacyGuardTests
{
    private static readonly string[] Forbidden =
    {
        "UserNotificationListener", "Windows.UI.Notifications", "GetWindowText", "QueryFullProcessImageName", "ProcessName", "WindowTitle",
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

    private static string Controller() => PetSources.Controller();

    private static IEnumerable<string> PlayfulFiles() =>
        Directory.EnumerateFiles(Path.Combine(FindRepoRoot(), "src", "DesktopPet.Core", "Playful"), "*.cs", SearchOption.AllDirectories);

    /// <summary>The scanner under test: returns every forbidden token found in the text.</summary>
    internal static IReadOnlyList<string> Scan(string text) => Forbidden.Where(t => text.Contains(t, StringComparison.Ordinal)).ToList();

    [Fact]
    public void The_scanner_flags_a_synthetic_bad_source_and_passes_a_clean_one()
    {
        Scan("var n = NativeMethods.GetWindowText(h, b, 10);").ShouldContain("GetWindowText");
        Scan("p.ProcessName").ShouldContain("ProcessName");
        Scan("using Windows.UI.Notifications;").ShouldContain("Windows.UI.Notifications");
        Scan("NotificationStateProbe.Read();").ShouldBeEmpty();
    }

    [Fact]
    public void Playful_folder_has_files_and_none_use_a_forbidden_token()
    {
        var files = PlayfulFiles().ToList();
        files.Count.ShouldBeGreaterThanOrEqualTo(5);
        foreach (var f in files) Scan(File.ReadAllText(f)).ShouldBeEmpty(f);
    }

    [Fact]
    public void BatteryProbe_and_WindowSurfaces_use_no_forbidden_token()
    {
        var dir = Path.Combine(FindRepoRoot(), "src", "DesktopPet.Platform.Windows");
        foreach (var name in new[] { "BatteryProbe.cs", "WindowSurfaces.cs" })
            Scan(File.ReadAllText(Path.Combine(dir, name))).ShouldBeEmpty(name);
    }

    [Fact]
    public void The_eight_controller_helper_bodies_use_no_forbidden_token()
    {
        var bodies = ReactionWiringGuardTests.HelperBodies(Controller());
        bodies.Count.ShouldBe(8); // 10-14 deliberate: was 7 -> 8 (adds OnWindowClosedReaction)
        foreach (var b in bodies) Scan(b).ShouldBeEmpty();
    }

    [Fact]
    public void Every_React_log_line_is_a_single_plain_string_literal()
    {
        var plain = new Regex("^\\s*(case [A-Za-z.]+: )?LocalLog\\.Default\\.Write\\(\"INFO\", \"React: [a-z ]+\"\\);( break;)?\\s*$");
        var lines = Controller().Split('\n').Where(l => l.Contains("React:")).ToList();
        lines.Count.ShouldBe(6); // 10-14 deliberate: was 5 -> 6 (adds React: window closed)
        foreach (var l in lines)
        {
            plain.IsMatch(l.TrimEnd('\r')).ShouldBeTrue(l);
            l.ShouldNotContain("$");
            l.ShouldNotContain("+");
            l.ShouldNotContain("string.Format");
        }
    }

    [Fact]
    public void The_exact_set_of_React_literals_is_the_six_constants()
    {
        var found = Regex.Matches(Controller(), "\"(React: [^\"]*)\"").Select(m => m.Groups[1].Value).OrderBy(x => x).ToArray();
        found.ShouldBe(new[] { "React: battery low", "React: dodge", "React: time morning", "React: time night", "React: window closed", "React: windows burst" });
    }

    [Fact]
    public void ShowReaction_logs_only_inside_the_fixed_switch()
    {
        var body = ReactionWiringGuardTests.MethodBody(Controller(), "private void ShowReaction(ReactionPlan plan, TimeSpan now)");
        Regex.Matches(body, "LocalLog\\.Default\\.Write\\(").Count.ShouldBe(5); // 10-14 deliberate: was 4 -> 5 (new WindowClosed arm)
        body.ShouldNotContain("plan.Kind.ToString");
        body.ShouldNotContain("$\"");
    }

    [Fact]
    public void Own_process_exclusion_line_is_still_in_WindowSurfaces()
    {
        var text = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.Platform.Windows", "WindowSurfaces.cs"));
        text.ShouldContain("pid == (uint)Environment.ProcessId");
        Regex.IsMatch(text, @"if \(pid == \(uint\)Environment\.ProcessId\) return false;").ShouldBeTrue();
    }

    [Fact]
    public void WindowFacts_has_no_string_member()
    {
        var t = typeof(WindowFacts);
        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            p.PropertyType.ShouldNotBe(typeof(string), p.Name);
        foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            f.FieldType.ShouldNotBe(typeof(string), f.Name);
        foreach (var c in t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            foreach (var p in c.GetParameters()) p.ParameterType.ShouldNotBe(typeof(string), p.Name);
    }

    [Fact]
    public void Playful_folder_has_no_DllImport_and_no_Avalonia()
    {
        foreach (var f in PlayfulFiles())
        {
            var text = File.ReadAllText(f);
            text.ShouldNotContain("DllImport", customMessage: f);
            text.ShouldNotContain("Avalonia", customMessage: f);
            text.ShouldNotContain("LibraryImport", customMessage: f);
        }
    }

    [Fact]
    public void No_notification_arrival_code_exists_in_the_controller()
    {
        // D-09: only the quiet-time bubble suppression touches notification state, through the existing enum-only probe.
        var src = Controller();
        src.ShouldNotContain("UserNotificationListener");
        src.ShouldNotContain("Windows.UI.Notifications");
        src.ShouldNotContain("ToastNotification");
    }
}

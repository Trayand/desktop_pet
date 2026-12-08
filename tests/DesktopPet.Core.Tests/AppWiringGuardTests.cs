using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 07-17 source guards (T-07-83/85): App subscribes to prank notices before StartPranks, starts pranks only after
/// the tray exists, guards the restore handler, and holds no prank logic. Token presence and relative order only.
/// </summary>
public class AppWiringGuardTests
{
    private static readonly string[] Forbidden =
    {
        "PrankGate", "PrankVerification", "IDesktopIconWriter", "SetCursorPos", "SetWindowPos",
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

    private static string App() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.App", "App.axaml.cs"));

    private static int At(string s, string t) => s.IndexOf(t, StringComparison.Ordinal);

    private static string RestoreRegion(string s)
    {
        var a = At(s, "RestoreIconsRequested");
        a.ShouldBeGreaterThanOrEqualTo(0);
        var b = s.IndexOf(");", a, StringComparison.Ordinal);
        b.ShouldBeGreaterThan(a);
        return s.Substring(a, b - a + 2);
    }

    /// <summary>Pure helper: ordering and token violations.</summary>
    internal static List<string> Violations(string s)
    {
        var v = new List<string>();
        var sub = At(s, "SubscribePrankNotices");
        var start = At(s, "StartPranks(");
        var tray = At(s, "CreateTray();");
        if (sub < 0) v.Add("missing: SubscribePrankNotices");
        if (start < 0) v.Add("missing: StartPranks(");
        if (sub >= 0 && start >= 0 && sub > start) v.Add("StartPranks before SubscribePrankNotices");
        if (tray >= 0 && start >= 0 && tray > start) v.Add("StartPranks before CreateTray");
        if (!s.Contains("RestoreIcons()", StringComparison.Ordinal)) v.Add("missing: RestoreIcons()");
        if (!s.Contains("PrankCopy.RestoreMessage", StringComparison.Ordinal)) v.Add("missing: PrankCopy.RestoreMessage");
        if (s.Contains("No icon moves to undo", StringComparison.Ordinal)) v.Add("stub text present");
        foreach (var f in Forbidden)
            if (s.Contains(f, StringComparison.Ordinal)) v.Add("forbidden: " + f);
        return v;
    }

    [Fact]
    public void App_has_no_violations() => Violations(App()).ShouldBeEmpty();

    [Fact]
    public void Subscribe_precedes_StartPranks() => At(App(), "SubscribePrankNotices").ShouldBeLessThan(At(App(), "StartPranks("));

    [Fact]
    public void CreateTray_precedes_StartPranks() => At(App(), "CreateTray();").ShouldBeLessThan(At(App(), "StartPranks("));

    [Fact]
    public void Restore_uses_real_counts_and_copy()
    {
        var s = App();
        s.ShouldContain("RestoreIcons()");
        s.ShouldContain("PrankCopy.RestoreMessage");
        s.ShouldNotContain("No icon moves to undo");
    }

    [Fact]
    public void Restore_handler_is_guarded() => RestoreRegion(App()).ShouldContain("AppGuard");

    [Fact]
    public void App_holds_no_prank_logic()
    {
        var s = App();
        foreach (var f in Forbidden) s.ShouldNotContain(f);
    }

    [Fact]
    public void Bad_order_is_reported()
    {
        const string bad = "CreateTray();\nStartPranks();\nSubscribePrankNotices\nRestoreIcons() PrankCopy.RestoreMessage";
        Violations(bad).ShouldContain("StartPranks before SubscribePrankNotices");
    }
}

using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>D-21 / D-20 regression guard (T-01, T-02): hidden reads, show paths and silent quit-abort sites in source.</summary>
public class EffectiveHiddenSourceTests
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

    private static string[] Lines(params string[] rel) =>
        File.ReadAllLines(Path.Combine(new[] { FindRepoRoot() }.Concat(rel).ToArray()));

    private static string[] Controller() => PetSources.ControllerLines();

    private static bool IsComment(string line)
    {
        var t = line.TrimStart();
        return t.StartsWith("//") || t.StartsWith("/*") || t.StartsWith("*");
    }

    private static readonly Regex MethodDecl = new(
        @"^\s*(?:(?:public|private|internal|protected|static|async|override|virtual)\s+)+[\w<>\[\],.?\s]+?\s(\w+)\s*\(", RegexOptions.Compiled);

    /// <summary>Name of the nearest preceding method declaration (0-based index).</summary>
    private static string MethodAt(string[] lines, int index)
    {
        for (int i = index; i >= 0; i--)
        {
            if (IsComment(lines[i])) continue;
            var m = MethodDecl.Match(lines[i]);
            if (m.Success && !lines[i].Contains(" new ") && !lines[i].TrimEnd().EndsWith(";")) return m.Groups[1].Value;
        }
        return "";
    }

    [Fact]
    public void Every_fsGate_IsHidden_read_is_marked_fullscreen_only()
    {
        var lines = Controller();
        var bad = new List<string>();
        for (int i = 0; i < lines.Length; i++)
            if (!IsComment(lines[i]) && lines[i].Contains("_fsGate.IsHidden") && !lines[i].Contains("fullscreen-only"))
                bad.Add($"PetController.cs:{i + 1} rule D-21: unmarked _fsGate.IsHidden read (use _vis.IsHidden)");
        bad.ShouldBeEmpty(string.Join(Environment.NewLine, bad));
    }

    [Fact]
    public void SetVisible_true_lives_only_in_ExitHidden_and_WakePet()
    {
        var lines = Controller();
        var found = new List<(int line, string method)>();
        for (int i = 0; i < lines.Length; i++)
            if (!IsComment(lines[i]) && lines[i].Contains("_window.SetVisible(true)"))
                found.Add((i + 1, MethodAt(lines, i)));
        var bad = found.Where(f => f.method != "ExitHidden" && f.method != "WakePet")
            .Select(f => $"PetController.cs:{f.line} rule D-21: SetVisible(true) in {f.method}").ToList();
        bad.ShouldBeEmpty(string.Join(Environment.NewLine, bad));
        found.Count.ShouldBe(2, "exactly two SetVisible(true) lines (ExitHidden, WakePet)");
    }

    [Fact]
    public void ExitHidden_has_two_call_sites_and_WakePet_is_guarded()
    {
        var lines = Controller();
        var calls = new List<int>();
        for (int i = 0; i < lines.Length; i++)
            if (!IsComment(lines[i]) && lines[i].Contains("ExitHidden(") && !lines[i].Contains("void ExitHidden("))
                calls.Add(i + 1);
        calls.Count.ShouldBe(2, "PetController.cs ExitHidden call sites: " + string.Join(",", calls));
        calls.Select(c => MethodAt(lines, c - 1)).OrderBy(x => x).ShouldBe(new[] { "EvaluateFullscreen", "ShowPet" });

        int wake = Array.FindIndex(lines, l => l.Contains("void WakePet("));
        wake.ShouldBeGreaterThanOrEqualTo(0);
        int vis = Array.FindIndex(lines, wake, l => l.Contains("_window.SetVisible(true)") && !IsComment(l));
        vis.ShouldBeGreaterThan(wake);
        string.Join("\n", lines[wake..vis]).ShouldContain("_vis.CanShowWindow", customMessage: $"PetController.cs:{vis + 1} WakePet show must be guarded");
    }

    [Fact]
    public void Hide_sites_use_silent_HideAll_and_no_plain_HideAll_remains()
    {
        var lines = Controller();
        var silentIn = new HashSet<string>();
        var bad = new List<string>();
        for (int i = 0; i < lines.Length; i++)
        {
            if (IsComment(lines[i])) continue;
            if (lines[i].Contains("_fx.HideAll(silentQuitAbort: true)")) silentIn.Add(MethodAt(lines, i));
            else if (lines[i].Contains("_fx.HideAll(") && MethodAt(lines, i) != "Dispose")
                bad.Add($"PetController.cs:{i + 1} rule D-20: non-silent _fx.HideAll outside Dispose");
        }
        bad.ShouldBeEmpty(string.Join(Environment.NewLine, bad));
        foreach (var m in new[] { "EnterHidden", "Conceal", "EnterSleep", "EnterSystemPause" })
            silentIn.ShouldContain(m, "silent HideAll missing in " + m);
    }

    [Fact]
    public void PropsHost_SetVisible_true_is_guarded_by_concealment()
    {
        var lines = Lines("src", "DesktopPet.Platform.Windows", "PropsHost.cs");
        var bad = new List<string>();
        for (int i = 0; i < lines.Length; i++)
        {
            if (IsComment(lines[i]) || !lines[i].Contains("SetVisible(true)")) continue;
            var method = MethodAt(lines, i);
            bool nearby = false;
            for (int j = Math.Max(0, i - (method == "SetConcealed" ? 12 : 6)); j <= i; j++)
                if (lines[j].Contains("_concealed") || lines[j].Contains("IsConcealed")) nearby = true;
            if ((method != "RefreshProp" && method != "SetConcealed") || !nearby)
                bad.Add($"PropsHost.cs:{i + 1} rule D-21: SetVisible(true) in {method} not guarded by concealment");
        }
        bad.ShouldBeEmpty(string.Join(Environment.NewLine, bad));
    }
}

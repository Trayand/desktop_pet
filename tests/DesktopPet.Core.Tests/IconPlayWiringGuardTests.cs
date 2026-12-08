using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 07-15 guard (T-07-70): the controller's icon-play path is wired and READ-ONLY. It may hold the reader only;
/// no writer, move, cross-process memory or list-view message names may appear in PetController.cs.
/// </summary>
public class IconPlayWiringGuardTests
{
    private static readonly string[] Required =
    {
        "IconPlayDirector", "DesktopShellFactory", "OnTaskbarCreated", "UntilIconPlay", "SetPlayTarget", "ReportFailure(\"icon play\"",
    };

    private static readonly string[] Forbidden =
    {
        "IDesktopIconWriter", "MoveIcon", "SelectAndPositionItems", "LVM_", "VirtualAllocEx", "ReadProcessMemory",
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

    private static string ControllerText() => PetSources.Controller();

    /// <summary>Pure helper: every guard violation found in the given controller source.</summary>
    internal static List<string> Violations(string source)
    {
        var v = new List<string>();
        foreach (var r in Required)
            if (!source.Contains(r, StringComparison.Ordinal)) v.Add("missing: " + r);
        foreach (var f in Forbidden)
            if (source.Contains(f, StringComparison.Ordinal)) v.Add("forbidden: " + f);
        foreach (var s in CallSiteSegments(source))
            if (s.Contains("return;", StringComparison.Ordinal)) v.Add("call site skips its catch");
        if (!source.Contains("(_shell as IDisposable)?.Dispose()", StringComparison.Ordinal)) v.Add("missing: shell cleanup in Dispose");
        return v;
    }

    /// <summary>Text from each 'UpdateIconPlay(' call (not the declaration) to the next 'catch'.</summary>
    private static IEnumerable<string> CallSiteSegments(string source)
    {
        int at = 0;
        while ((at = source.IndexOf("UpdateIconPlay(", at, StringComparison.Ordinal)) >= 0)
        {
            int lineStart = source.LastIndexOf('\n', at) + 1;
            var prefix = source[lineStart..at];
            int next = source.IndexOf("catch", at, StringComparison.Ordinal);
            // The segment also ends at the enclosing method's closing brace (4-space indent).
            var methodEnd = System.Text.RegularExpressions.Regex.Match(source[at..], @"\r?\n    \}");
            if (methodEnd.Success && (next < 0 || at + methodEnd.Index < next)) next = at + methodEnd.Index;
            if (!prefix.Contains("void ", StringComparison.Ordinal) && next > at)
                yield return source[at..next];
            at += "UpdateIconPlay(".Length;
        }
    }

    [Fact]
    public void RealController_HasNoViolations() => Violations(ControllerText()).ShouldBeEmpty();

    [Fact]
    public void RealController_HoldsOnlyTheReader()
    {
        var text = ControllerText();
        text.ShouldContain("IDesktopShellReader");
        foreach (var f in Forbidden) text.ShouldNotContain(f);
    }

    [Fact]
    public void RealController_HasAtLeastOneIconPlayCallSite()
    {
        CallSiteSegments(ControllerText()).Count().ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void Guard_FailsOnInjectedMoveIcon()
    {
        var bad = ControllerText() + "\n_ = shell.MoveIcon(h, 0, 0, p);";
        Violations(bad).ShouldContain("forbidden: MoveIcon");
    }

    [Fact]
    public void Guard_FailsOnInjectedWriterAndMemoryNames()
    {
        var bad = ControllerText() + "\nIDesktopIconWriter w; ReadProcessMemory(); VirtualAllocEx(); LVM_GETITEM";
        var v = Violations(bad);
        v.ShouldContain("forbidden: IDesktopIconWriter");
        v.ShouldContain("forbidden: ReadProcessMemory");
        v.ShouldContain("forbidden: VirtualAllocEx");
        v.ShouldContain("forbidden: LVM_");
    }

    [Fact]
    public void Guard_FailsWhenRequiredWiringIsMissing()
    {
        var v = Violations("class PetController { }");
        v.ShouldContain("missing: IconPlayDirector");
        v.ShouldContain("missing: UntilIconPlay");
        v.ShouldContain("missing: ReportFailure(\"icon play\"");
    }

    [Fact]
    public void Guard_FailsWhenCallSiteReturnsBeforeCatch()
    {
        var bad = ControllerText() + "\ntry { UpdateIconPlay(now); return; } catch { }";
        Violations(bad).ShouldContain("call site skips its catch");
    }
}

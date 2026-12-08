using System.Text;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 7 source scan (D-14/D-16/D-17, W6/W-2). Pins forbidden injection/hook APIs under src/, confines the guarded
/// icon writer to two files, and makes test code unable to read the real desktop by accident. Plain string scanning, no
/// Roslyn. Limitation: the comment stripper tracks normal, verbatim and char literals but not raw string literals.
/// </summary>
public class ForbiddenApiScanTests
{
    private const string ShellComInterfaces = "src/DesktopPet.Platform.Windows/Shell/ShellComInterfaces.cs";
    private const string DesktopShell = "src/DesktopPet.Platform.Windows/Shell/DesktopShell.cs";
    private const string ThisFile = "tests/DesktopPet.Core.Tests/ForbiddenApiScanTests.cs";
    private const string ShellReadTests = "tests/DesktopPet.Platform.Windows.Tests/DesktopShellReadTests.cs";
    private const string PrankReadTests = "tests/DesktopPet.Platform.Windows.Tests/PrankAdapterLiveReadTests.cs";

    private static readonly string[] ForbiddenInSrc =
    {
        "LVM_GETITEMRECT", "VirtualAllocEx", "ReadProcessMemory", "WriteProcessMemory", "ClipCursor", "SetWindowsHookEx",
    };

    private static readonly string[] WriterTokens = { "SelectAndPositionItems", "SVSI_SELECT" };

    private static readonly Regex AlwaysTrueSeam = new(
        @"\b(iconsVerified|cursorVerified|windowsVerified)\s*[:=]\s*(static\s+)?(\(\s*\)|_|\w+)\s*=>\s*true\b",
        RegexOptions.Compiled);

    // ---- pure helpers -------------------------------------------------------------------------------------------

    /// <summary>Removes //, /* */ and /// comments; string and char literals are copied through untouched.</summary>
    internal static string StripComments(string text)
    {
        var sb = new StringBuilder(text.Length);
        int i = 0, n = text.Length;
        while (i < n)
        {
            char c = text[i];
            char next = i + 1 < n ? text[i + 1] : '\0';
            if (c == '/' && next == '/')
            {
                while (i < n && text[i] != '\n') i++;
            }
            else if (c == '/' && next == '*')
            {
                i += 2;
                while (i < n && !(text[i] == '*' && i + 1 < n && text[i + 1] == '/'))
                {
                    if (text[i] == '\n') sb.Append('\n');
                    i++;
                }
                i = Math.Min(n, i + 2);
            }
            else if (c == '@' && next == '"')
            {
                sb.Append("@\"");
                i += 2;
                while (i < n)
                {
                    sb.Append(text[i]);
                    if (text[i] == '"')
                    {
                        if (i + 1 < n && text[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                        i++;
                        break;
                    }
                    i++;
                }
            }
            else if (c == '"' || c == '\'')
            {
                sb.Append(c);
                i++;
                while (i < n && text[i] != c && text[i] != '\n')
                {
                    if (text[i] == '\\' && i + 1 < n) { sb.Append(text[i]); i++; }
                    sb.Append(text[i]);
                    i++;
                }
                if (i < n && text[i] == c) { sb.Append(c); i++; }
            }
            else
            {
                sb.Append(c);
                i++;
            }
        }
        return sb.ToString();
    }

    private static string Strip(string path, string text)
        => path.EndsWith(".cs", StringComparison.Ordinal) ? StripComments(text) : text;

    /// <summary>Text between the parenthesis at <paramref name="open"/> and its match, or null when unbalanced.</summary>
    private static string? BalancedArgs(string text, int open)
    {
        int depth = 0;
        for (int i = open; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')' && --depth == 0) return text.Substring(open + 1, i - open - 1);
        }
        return null;
    }

    private static bool HasTopLevelComma(string args)
    {
        int depth = 0;
        foreach (var c in args)
        {
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == ',' && depth == 0) return true;
        }
        return false;
    }

    private static IEnumerable<string> CallsMissing(string path, string text, string call, Func<string, bool> ok, string what)
    {
        int from = 0;
        while ((from = text.IndexOf(call, from, StringComparison.Ordinal)) >= 0)
        {
            int open = from + call.Length - 1;
            var args = BalancedArgs(text, open);
            if (args is null || !ok(args)) yield return $"{path} :: {call} without {what}";
            from = open + 1;
        }
    }

    private static bool IsExactExempt(string path) => path is ThisFile or ShellReadTests or PrankReadTests;

    /// <summary>One entry per rule violation. Keys are repo-relative paths using '/'.</summary>
    internal static List<string> Violations(IReadOnlyDictionary<string, string> files)
    {
        var hits = new List<string>();
        foreach (var (path, raw) in files)
        {
            var text = Strip(path, raw);
            bool inSrc = path.StartsWith("src/", StringComparison.Ordinal);
            bool inTests = path.StartsWith("tests/", StringComparison.Ordinal);

            if (inSrc)
            {
                foreach (var token in ForbiddenInSrc)
                    if (text.Contains(token, StringComparison.Ordinal)) hits.Add($"{path} :: {token}");

                bool writerFile = path is ShellComInterfaces or DesktopShell;
                foreach (var token in WriterTokens)
                {
                    if (!Regex.IsMatch(text, @"\b" + token + @"\b")) continue;
                    if (token == "SVSI_SELECT" || !writerFile) hits.Add($"{path} :: {token}");
                }
            }

            if (inTests && !IsExactExempt(path))
            {
                hits.AddRange(CallsMissing(path, text, "new DesktopShell(", a => a.Contains("sourceFactory:", StringComparison.Ordinal), "sourceFactory:"));
                hits.AddRange(CallsMissing(path, text, "new WindowMover(", a => a.Contains("candidateSource:", StringComparison.Ordinal), "candidateSource:"));
                hits.AddRange(CallsMissing(path, text, "ElevationProbe.IsElevated(", HasTopLevelComma, "a reader seam argument"));
            }

            bool seamAllowed = path.StartsWith("tools/IconSpike/", StringComparison.Ordinal) || inTests;
            if (!seamAllowed && path.EndsWith(".cs", StringComparison.Ordinal) && AlwaysTrueSeam.IsMatch(text))
                hits.Add($"{path} :: always-true verified seam");
        }
        return hits;
    }

    // ---- real tree ----------------------------------------------------------------------------------------------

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

    private static Dictionary<string, string> ReadTree()
    {
        var root = FindRepoRoot();
        var sep = Path.DirectorySeparatorChar;
        var map = new Dictionary<string, string>();
        void Add(string sub, string pattern)
        {
            var dir = Path.Combine(root, sub);
            if (!Directory.Exists(dir)) return;
            foreach (var file in Directory.EnumerateFiles(dir, pattern, SearchOption.AllDirectories))
            {
                if (file.Contains(sep + "bin" + sep) || file.Contains(sep + "obj" + sep)) continue;
                map[Path.GetRelativePath(root, file).Replace('\\', '/')] = File.ReadAllText(file);
            }
        }
        Add("src", "*.cs");
        Add("src", "NativeMethods.txt");
        Add("tools", "*.cs");
        Add("tests", "*.cs");
        return map;
    }

    private static List<string> Scan(params (string Path, string Text)[] files)
        => Violations(files.ToDictionary(f => f.Path, f => f.Text));

    [Fact]
    public void Real_tree_has_no_violations() => Violations(ReadTree()).ShouldBeEmpty();

    [Fact]
    public void Real_tree_scan_actually_sees_files()
    {
        var tree = ReadTree();
        tree.Keys.ShouldContain(k => k.StartsWith("src/", StringComparison.Ordinal));
        tree.Keys.ShouldContain(k => k.StartsWith("tests/", StringComparison.Ordinal));
        tree.Keys.ShouldContain(ThisFile);
    }

    // ---- StripComments ------------------------------------------------------------------------------------------

    [Fact]
    public void StripComments_removes_line_block_and_xml_doc_comments()
    {
        var s = StripComments("a // VirtualAllocEx\n/// ReadProcessMemory\n/* WriteProcessMemory\n x */ b");
        s.ShouldNotContain("VirtualAllocEx");
        s.ShouldNotContain("ReadProcessMemory");
        s.ShouldNotContain("WriteProcessMemory");
        s.ShouldContain("a ");
        s.ShouldContain(" b");
    }

    [Fact]
    public void StripComments_keeps_code_after_slashes_inside_string_literals()
    {
        var s = StripComments("var u = \"http://x\"; var h = ClipCursor(r);");
        s.ShouldContain("ClipCursor");
        s.ShouldContain("http://x");
    }

    // ---- forbidden tokens ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData("LVM_GETITEMRECT")]
    [InlineData("VirtualAllocEx")]
    [InlineData("ReadProcessMemory")]
    [InlineData("WriteProcessMemory")]
    [InlineData("ClipCursor")]
    [InlineData("SetWindowsHookEx")]
    public void Forbidden_token_in_src_code_is_a_violation(string token)
        => Scan(("src/DesktopPet.Core/X.cs", $"class X {{ void M() {{ {token}(); }} }}")).Count.ShouldBe(1);

    [Fact]
    public void Forbidden_token_only_in_a_comment_is_not_a_violation()
        => Scan(("src/DesktopPet.Core/X.cs", "// ClipCursor is forbidden\n/// VirtualAllocEx too\nclass X { }")).ShouldBeEmpty();

    [Fact]
    public void Forbidden_token_in_native_methods_txt_is_a_violation()
        => Scan(("src/DesktopPet.Platform.Windows/NativeMethods.txt", "GetCursorPos\nReadProcessMemory\n")).Count.ShouldBe(1);

    [Fact]
    public void Forbidden_token_under_tests_is_not_a_src_violation()
        => Scan(("tests/Some.Tests/A.cs", "class A { string s = \"ClipCursor\"; }")).ShouldBeEmpty();

    // ---- guarded writer -----------------------------------------------------------------------------------------

    [Fact]
    public void SelectAndPositionItems_in_a_third_src_file_is_a_violation()
        => Scan(("src/DesktopPet.Platform.Windows/Shell/Other.cs", "class O { void M(){ v.SelectAndPositionItems(); } }")).Count.ShouldBe(1);

    [Fact]
    public void SelectAndPositionItems_is_allowed_in_the_two_guarded_files()
        => Scan((ShellComInterfaces, "void SelectAndPositionItems();"), (DesktopShell, "v.SelectAndPositionItems();")).ShouldBeEmpty();

    [Fact]
    public void SVSI_SELECT_is_forbidden_even_in_the_guarded_files()
        => Scan((DesktopShell, "var f = SVSI_SELECT;")).Count.ShouldBe(1);

    [Fact]
    public void SVSI_POSITIONITEM_is_not_mistaken_for_SVSI_SELECT()
        => Scan((DesktopShell, "var f = SVSI_POSITIONITEM | SVSI_NOTAKEFOCUS;")).ShouldBeEmpty();

    // ---- un-injected real-desktop readers in tests --------------------------------------------------------------

    [Fact]
    public void Test_creating_DesktopShell_without_sourceFactory_is_a_violation()
        => Scan(("tests/Some.Tests/A.cs", "var s = new DesktopShell(log, clock);")).Count.ShouldBe(1);

    [Fact]
    public void Test_creating_DesktopShell_with_sourceFactory_is_fine()
        => Scan(("tests/Some.Tests/A.cs", "var s = new DesktopShell(log, sourceFactory: () => fake);")).ShouldBeEmpty();

    [Fact]
    public void Test_creating_WindowMover_without_candidateSource_is_a_violation()
        => Scan(("tests/Some.Tests/A.cs", "var m = new WindowMover(log);")).Count.ShouldBe(1);

    [Fact]
    public void Test_creating_WindowMover_with_candidateSource_is_fine()
        => Scan(("tests/Some.Tests/A.cs", "var m = new WindowMover(log, candidateSource: fake);")).ShouldBeEmpty();

    [Fact]
    public void ElevationProbe_IsElevated_needs_a_second_argument()
    {
        Scan(("tests/Some.Tests/A.cs", "var e = ElevationProbe.IsElevated(pid);")).Count.ShouldBe(1);
        Scan(("tests/Some.Tests/A.cs", "var e = ElevationProbe.IsElevated(pid, fakeReader);")).ShouldBeEmpty();
        Scan(("tests/Some.Tests/A.cs", "var e = ElevationProbe.IsElevated(Make(1, 2));")).Count.ShouldBe(1);
    }

    [Fact]
    public void Exemption_is_by_exact_path_not_by_env_var_token()
    {
        const string body = "// DESKTOPPET_SHELL_TESTS\nvar s = new DesktopShell(log);";
        Scan(("tests/Other.Tests/Mentions.cs", body)).Count.ShouldBe(1);
        Scan((ShellReadTests, body), (PrankReadTests, body)).ShouldBeEmpty();
    }

    // ---- always-true verified seam ------------------------------------------------------------------------------

    [Theory]
    [InlineData("cursorVerified: () => true")]
    [InlineData("iconsVerified: static () => true")]
    [InlineData("windowsVerified: _ => true")]
    public void Always_true_seam_in_src_is_a_violation(string arg)
        => Scan(("src/DesktopPet.App/Program.cs", $"var m = new Mover({arg});")).Count.ShouldBe(1);

    [Fact]
    public void Always_true_seam_is_allowed_only_under_IconSpike_and_tests()
    {
        const string text = "var m = new Mover(cursorVerified: () => true);";
        Scan(("tools/IconSpike/Program.cs", text)).ShouldBeEmpty();
        Scan(("tests/Some.Tests/A.cs", text)).ShouldBeEmpty();
        Scan(("tools/Other/Program.cs", text)).Count.ShouldBe(1);
    }

    [Fact]
    public void Real_verified_seam_in_src_is_fine()
        => Scan(("src/DesktopPet.App/Program.cs", "var m = new Mover(cursorVerified: () => probe.IsVerified());")).ShouldBeEmpty();
}

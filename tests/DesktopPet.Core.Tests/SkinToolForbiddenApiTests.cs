using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 12 scoped guard (D-10, D-17): the Shimeji-format reader and the skin tool never evaluate source text, load code,
/// use the network, resolve external XML or bulk-extract archives. Plain string scanning after comment removal.
/// </summary>
public class SkinToolForbiddenApiTests
{
    private const string ShimejiFolder = "src/DesktopPet.Core/Packs/Shimeji";
    private const string ToolFolder = "tools/DesktopPet.PackTool";

    private static readonly string[] Forbidden =
    {
        "CSharpScript", "Microsoft.CodeAnalysis", "System.Linq.Expressions", "DataTable", "DynamicInvoke", "Assembly.Load",
        "Activator.CreateInstance", "XmlUrlResolver", "DtdProcessing.Parse", "System.Net", "ExtractToDirectory",
        "Process.Start",
    };

    /// <summary>One entry per file and token found outside comments.</summary>
    internal static List<string> Violations(IReadOnlyDictionary<string, string> files)
    {
        var hits = new List<string>();
        foreach (var (path, raw) in files)
        {
            var text = ForbiddenApiScanTests.StripComments(raw);
            foreach (var token in Forbidden)
                if (text.Contains(token, StringComparison.Ordinal)) hits.Add($"{path} :: {token}");
        }
        return hits;
    }

    private static Dictionary<string, string> ReadTree()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) dir = dir.Parent;
        var root = dir?.FullName ?? throw new InvalidOperationException("DesktopPet.sln not found");
        var sep = Path.DirectorySeparatorChar;
        var map = new Dictionary<string, string>();
        foreach (var folder in new[] { ShimejiFolder, ToolFolder })
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(root, file);
                if (file.Contains(sep + "bin" + sep) || file.Contains(sep + "obj" + sep)) continue;
                map[relative.Replace('\\', '/')] = File.ReadAllText(file);
            }
        }
        return map;
    }

    private static List<string> Scan(string text)
        => Violations(new Dictionary<string, string> { [ShimejiFolder + "/X.cs"] = text });

    [Fact]
    public void Real_tree_has_no_violations() => Violations(ReadTree()).ShouldBeEmpty();

    [Fact]
    public void Real_tree_scan_sees_files_in_both_folders()
    {
        var tree = ReadTree();
        tree.Keys.ShouldContain(ShimejiFolder + "/ShimejiReader.cs");
        tree.Keys.ShouldContain(k => k.StartsWith(ToolFolder + "/", StringComparison.Ordinal));
        tree.Keys.ShouldNotContain(k => k.Contains("/obj/") || k.Contains("/bin/"));
    }

    [Theory]
    [InlineData("CSharpScript")]
    [InlineData("Microsoft.CodeAnalysis")]
    [InlineData("System.Linq.Expressions")]
    [InlineData("DataTable")]
    [InlineData("DynamicInvoke")]
    [InlineData("Assembly.Load")]
    [InlineData("Activator.CreateInstance")]
    [InlineData("XmlUrlResolver")]
    [InlineData("DtdProcessing.Parse")]
    [InlineData("System.Net")]
    [InlineData("ExtractToDirectory")]
    [InlineData("Process.Start")]
    public void Each_token_in_code_is_a_violation(string token)
        => Scan($"class X {{ void M() {{ {token}(); }} }}").ShouldBe(new[] { $"{ShimejiFolder}/X.cs :: {token}" });

    [Fact]
    public void Comment_only_mention_is_not_a_violation()
        => Scan("// System.Linq.Expressions\n/// DataTable\n/* Process.Start */ class X { }").ShouldBeEmpty();

    [Fact]
    public void Null_xml_resolver_is_not_a_violation()
        => Scan("var s = new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit };").ShouldBeEmpty();
}

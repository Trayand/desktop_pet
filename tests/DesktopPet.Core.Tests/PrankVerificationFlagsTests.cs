using System.Text.RegularExpressions;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>D-14/D-16: the verified-on-this-PC constants must stay false and never be assigned elsewhere.</summary>
public class PrankVerificationFlagsTests
{
    private static readonly string[] Names = { "IconsVerified", "CursorVerified", "WindowsVerified" };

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

    private static string Source() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.Core", "Prank", "PrankVerification.cs"));

    [Fact]
    public void Constants_are_declared_const_bool_false()
    {
        var src = Source();
        foreach (var n in Names)
            Assert.Matches(new Regex(@"public\s+const\s+bool\s+" + n + @"\s*=\s*false\s*;"), src);
        Assert.DoesNotMatch(new Regex(@"=\s*true\s*;"), src);
    }

    [Fact]
    public void No_other_source_file_assigns_the_flags()
    {
        var root = Path.Combine(FindRepoRoot(), "src");
        var bad = new List<string>();
        var assign = new Regex(@"\b(" + string.Join("|", Names) + @")\s*(=[^=>]|\|=|&=)");
        foreach (var f in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) ||
                f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)) continue;
            if (Path.GetFileName(f) == "PrankVerification.cs") continue;
            foreach (var line in File.ReadAllLines(f))
            {
                var t = line.TrimStart();
                if (t.StartsWith("//") || t.StartsWith("*") || t.StartsWith("/*")) continue;
                if (assign.IsMatch(line)) bad.Add(f + ": " + line.Trim());
            }
        }
        Assert.Empty(bad);
    }
}

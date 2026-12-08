using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>D-05 / ROADMAP SC4: idle detection is a query; no input hook API may appear in src.</summary>
public class NoHooksTest
{
    private static readonly string[] Forbidden =
    {
        "SetWindowsHookEx", "WH_MOUSE_LL", "WH_KEYBOARD_LL", "WH_MOUSE", "WH_KEYBOARD", "RegisterRawInputDevices",
    };

    internal static List<string> FindForbidden(IEnumerable<string> lines)
    {
        var hits = new List<string>();
        foreach (var line in lines)
        {
            var t = line.TrimStart();
            if (t.StartsWith("//") || t.StartsWith("/*") || t.StartsWith("*")) continue;
            foreach (var token in Forbidden)
                if (line.Contains(token, StringComparison.Ordinal)) hits.Add(token + " :: " + t);
        }
        return hits;
    }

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

    [Fact]
    public void Source_has_no_input_hooks()
    {
        var src = Path.Combine(FindRepoRoot(), "src");
        var sep = Path.DirectorySeparatorChar;
        var hits = new List<string>();
        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(sep + "bin" + sep) || file.Contains(sep + "obj" + sep)) continue;
            foreach (var h in FindForbidden(File.ReadAllLines(file))) hits.Add(file + " :: " + h);
        }
        foreach (var file in Directory.EnumerateFiles(src, "NativeMethods.txt", SearchOption.AllDirectories))
        {
            if (file.Contains(sep + "bin" + sep) || file.Contains(sep + "obj" + sep)) continue;
            foreach (var h in FindForbidden(File.ReadAllLines(file))) hits.Add(file + " :: " + h);
        }
        hits.ShouldBeEmpty();
    }

    [Fact]
    public void Scanner_detects_forbidden_token()
    {
        FindForbidden(new[] { "var h = SetWindowsHookEx(WH_KEYBOARD_LL, p, 0, 0);" }).ShouldNotBeEmpty();
        FindForbidden(new[] { "// SetWindowsHookEx mentioned in a comment" }).ShouldBeEmpty();
    }
}

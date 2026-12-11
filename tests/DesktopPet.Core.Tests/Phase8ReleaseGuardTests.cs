using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 08-11 final guards: the three PrankVerification constants are exactly the owner-set literals (true since the
/// owner decision of 2026-12-11), and no NuGet package was added,
/// removed or changed (this also covers telemetry and updater packages). Source/project text scans only.
/// </summary>
public class Phase8ReleaseGuardTests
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

    [Fact]
    public void All_three_PrankVerification_constants_are_true_by_owner_decision_and_nothing_else_is_assigned()
    {
        var src = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.Core", "Prank", "PrankVerification.cs"));
        foreach (var n in new[] { "IconsVerified", "CursorVerified", "WindowsVerified" })
            Regex.IsMatch(src, @"public\s+const\s+bool\s+" + n + @"\s*=\s*true\s*;").ShouldBeTrue(n);
        Regex.Matches(src, @"=\s*true\s*;").Count.ShouldBe(3);
        Regex.IsMatch(src, @"=\s*false\s*;").ShouldBeFalse();
    }

    // Baseline captured 2026-11-06 (W12), re-confirmed against the csproj files on 2026-11-07.
    private static readonly string[] Baseline =
    {
        "src/DesktopPet.App/DesktopPet.App.csproj|Avalonia|12.1.4",
        "src/DesktopPet.App/DesktopPet.App.csproj|Avalonia.Desktop|12.1.4",
        "src/DesktopPet.App/DesktopPet.App.csproj|Avalonia.Themes.Fluent|12.1.4",
        "src/DesktopPet.App/DesktopPet.App.csproj|Velopack|1.2.161",
        "src/DesktopPet.Platform.Windows/DesktopPet.Platform.Windows.csproj|Microsoft.Windows.CsWin32|0.3.367",
        "src/DesktopPet.Platform.Windows/DesktopPet.Platform.Windows.csproj|SkiaSharp|3.119.4",
        "tests/DesktopPet.Core.Tests/DesktopPet.Core.Tests.csproj|xunit.v3|4.0.2",
        "tests/DesktopPet.Core.Tests/DesktopPet.Core.Tests.csproj|xunit.runner.visualstudio|4.0.1",
        "tests/DesktopPet.Core.Tests/DesktopPet.Core.Tests.csproj|Microsoft.NET.Test.Sdk|18.11.0",
        "tests/DesktopPet.Core.Tests/DesktopPet.Core.Tests.csproj|Shouldly|4.3.0",
        "tests/DesktopPet.Platform.Windows.Tests/DesktopPet.Platform.Windows.Tests.csproj|xunit.v3|4.0.2",
        "tests/DesktopPet.Platform.Windows.Tests/DesktopPet.Platform.Windows.Tests.csproj|xunit.runner.visualstudio|4.0.1",
        "tests/DesktopPet.Platform.Windows.Tests/DesktopPet.Platform.Windows.Tests.csproj|Microsoft.NET.Test.Sdk|18.11.0",
        "tests/DesktopPet.Platform.Windows.Tests/DesktopPet.Platform.Windows.Tests.csproj|Shouldly|4.3.0",
        "tests/DesktopPet.ArtGen.Tests/DesktopPet.ArtGen.Tests.csproj|xunit.v3|4.0.2",
        "tests/DesktopPet.ArtGen.Tests/DesktopPet.ArtGen.Tests.csproj|xunit.runner.visualstudio|4.0.1",
        "tests/DesktopPet.ArtGen.Tests/DesktopPet.ArtGen.Tests.csproj|Microsoft.NET.Test.Sdk|18.11.0",
        "tests/DesktopPet.ArtGen.Tests/DesktopPet.ArtGen.Tests.csproj|Shouldly|4.3.0",
        "tools/ArtGen.Core/ArtGen.Core.csproj|SkiaSharp|3.119.4",
    };

    [Fact]
    public void PackageReference_set_equals_the_hardcoded_baseline()
    {
        var root = FindRepoRoot();
        var rx = new Regex(@"<PackageReference\s+Include=""([^""]+)""\s+Version=""([^""]+)""", RegexOptions.IgnoreCase);
        var found = new List<string>();
        foreach (var top in new[] { "src", "tests", "tools" })
        {
            foreach (var f in Directory.EnumerateFiles(Path.Combine(root, top), "*.csproj", SearchOption.AllDirectories))
            {
                var sep = Path.DirectorySeparatorChar;
                if (f.Contains(sep + "obj" + sep) || f.Contains(sep + "bin" + sep)) continue;
                var rel = Path.GetRelativePath(root, f).Replace('\\', '/');
                var text = File.ReadAllText(f);
                // A PackageReference without an inline Version (central management or no version) must not exist either.
                Regex.Matches(text, @"<PackageReference\b").Count.ShouldBe(rx.Matches(text).Count, rel + " has a PackageReference the guard cannot read");
                foreach (Match m in rx.Matches(text))
                    found.Add(rel + "|" + m.Groups[1].Value + "|" + m.Groups[2].Value);
            }
        }
        found.OrderBy(x => x, StringComparer.Ordinal).ToArray()
            .ShouldBe(Baseline.OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void No_central_package_management_file_exists()
    {
        File.Exists(Path.Combine(FindRepoRoot(), "Directory.Packages.props")).ShouldBeFalse();
    }
}

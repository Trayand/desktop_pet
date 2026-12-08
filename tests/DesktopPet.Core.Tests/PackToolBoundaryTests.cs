using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 12 boundaries of the skin author tool: D-01 (small CLI, Core and Platform.Windows only, no packages) and
/// D-03 (a repo tool that never reaches the installer or release artifacts). Text scans only.
/// </summary>
public class PackToolBoundaryTests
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

    private static string Read(string relative) => File.ReadAllText(Path.Combine(FindRepoRoot(), relative));

    private static string ToolProject => Read("tools/DesktopPet.PackTool/DesktopPet.PackTool.csproj");

    private static bool MentionsPackTool(string text) => text.Contains("PackTool", StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void Tool_targets_the_windows_framework() =>
        ToolProject.ShouldContain("<TargetFramework>net10.0-windows10.0.17763.0</TargetFramework>");

    [Fact]
    public void Tool_references_only_Core_and_Platform_Windows_and_no_package()
    {
        var project = ToolProject;
        project.ShouldNotContain("PackageReference");
        project.ShouldNotContain("ArtGen");
        project.ShouldNotContain("Avalonia");
        var references = Regex.Matches(project, @"<ProjectReference\s+Include=""([^""]+)""")
            .Select(m => m.Groups[1].Value.Replace('\\', '/').Split('/')[^1])
            .Order(StringComparer.Ordinal).ToArray();
        references.ShouldBe(new[] { "DesktopPet.Core.csproj", "DesktopPet.Platform.Windows.csproj" });
        Regex.Matches(project, @"<ProjectReference\b").Count.ShouldBe(2);
    }

    [Theory]
    [InlineData("src/DesktopPet.App/DesktopPet.App.csproj")]
    [InlineData("scripts/pack.ps1")]
    [InlineData(".github/workflows/release.yml")]
    public void Shipping_files_never_mention_the_tool(string relative) =>
        MentionsPackTool(Read(relative)).ShouldBeFalse(relative);

    [Fact]
    public void Mention_predicate_detects_a_sample() =>
        MentionsPackTool("dotnet publish tools/DesktopPet.PackTool -c Release").ShouldBeTrue();

    [Fact]
    public void Solution_contains_the_tool() => Read("DesktopPet.sln").ShouldContain("DesktopPet.PackTool");
}

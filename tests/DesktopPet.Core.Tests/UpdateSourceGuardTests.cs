using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 08-06 source guards (D-18, D-22, T-08-24): one wrapper file, constant URL, DEBUG-only env reader.
/// Reads source text only; no network, no registry. Re-run after the owner replaces the placeholder URL.
/// </summary>
public class UpdateSourceGuardTests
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

    private static string Src(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { FindRepoRoot(), "src" }.Concat(parts).ToArray()));

    private static string Wrapper() => Src("DesktopPet.App", "VelopackUpdateSource.cs");

    private static string StripLineComments(string s) =>
        string.Join("\n", s.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));

    private static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(Path.Combine(FindRepoRoot(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                     && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));

    [Fact]
    public void Exactly_one_source_file_references_the_update_manager()
    {
        var hits = SourceFiles()
            .Where(f =>
            {
                var t = StripLineComments(File.ReadAllText(f));
                return t.Contains("UpdateManager", StringComparison.Ordinal) && t.Contains("Velopack", StringComparison.Ordinal);
            })
            .Select(Path.GetFileName)
            .ToList();
        hits.ShouldBe(new[] { "VelopackUpdateSource.cs" });
    }

    [Fact]
    public void Env_variable_appears_only_in_the_wrapper_and_only_inside_a_debug_block()
    {
        var files = SourceFiles()
            .Where(f => File.ReadAllText(f).Contains("DESKTOPPET_UPDATE_SOURCE", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();
        files.ShouldBe(new[] { "VelopackUpdateSource.cs" });

        var lines = Wrapper().Split('\n').Select(l => l.Trim()).ToList();
        var depth = 0;
        var debugDepth = 0;
        var seen = 0;
        foreach (var l in lines)
        {
            if (l.StartsWith("#if", StringComparison.Ordinal))
            {
                depth++;
                if (l == "#if DEBUG") debugDepth = depth;
            }
            else if (l.StartsWith("#else", StringComparison.Ordinal) || l.StartsWith("#elif", StringComparison.Ordinal))
            {
                if (depth == debugDepth && debugDepth > 0) debugDepth = 0; // the else branch is the Release branch
            }
            else if (l.StartsWith("#endif", StringComparison.Ordinal))
            {
                if (depth == debugDepth) debugDepth = 0;
                depth--;
            }
            else if (l.Contains("DESKTOPPET_UPDATE_SOURCE", StringComparison.Ordinal))
            {
                seen++;
                debugDepth.ShouldBeGreaterThan(0, "env variable read outside #if DEBUG: " + l);
            }
        }
        seen.ShouldBe(1);
    }

    [Fact]
    public void Wrapper_has_the_required_safety_shape()
    {
        var t = StripLineComments(Wrapper());
        t.ShouldContain("AllowVersionDowngrade = false");
        t.ShouldContain("restart: false");
        t.ShouldContain("silent: true");
        t.ShouldContain("StartsWith(\"http\"");
        Regex.IsMatch(t, "private const string RepoUrl = \"https://github\\.com/[^\"]+\";").ShouldBeTrue();
        t.ShouldNotContain("AppSettingsFile");
        t.ShouldNotContain("Session");
        t.ShouldNotContain("WinVerifyTrust");
    }

    [Theory]
    [InlineData("AppSettingsFile.cs")]
    [InlineData("PetStateFile.cs")]
    public void Persisted_files_carry_no_url_uri_or_source_property(string file)
    {
        var t = Src("DesktopPet.Core", "Persistence", file);
        var props = Regex.Matches(t, @"\b(?:public\s+)?(?:required\s+)?[\w<>\[\]?,. ]+\s+(\w+)\s*\{\s*get;");
        foreach (Match m in props)
        {
            var name = m.Groups[1].Value;
            name.ShouldNotContain("Url", Case.Insensitive);
            name.ShouldNotContain("Uri", Case.Insensitive);
            name.ShouldNotContain("Source", Case.Insensitive);
        }
        // positional record parameters too
        var ctor = Regex.Matches(t, @"\b(\w*(?:Url|Uri|Source)\w*)\s*[,)=]", RegexOptions.IgnoreCase);
        ctor.Count.ShouldBe(0, "found a url/uri/source member in " + file);
    }

    [Fact]
    public void Placeholder_guard_derives_from_the_IsConfigured_rule()
    {
        var t = StripLineComments(Wrapper());
        var url = Regex.Match(t, "private const string RepoUrl = \"([^\"]+)\";").Groups[1].Value;
        url.ShouldNotBeNullOrEmpty();

        // The rule in source must be exactly: starts with the GitHub https prefix and contains no TODO.
        t.ShouldContain("RepoUrl.StartsWith(\"https://github.com/\", StringComparison.Ordinal)");
        t.ShouldContain("!RepoUrl.Contains(\"TODO\", StringComparison.Ordinal)");
        t.ShouldContain("public bool IsConfigured => _localDirectory is not null || RepoConfigured;");

        var expected = url.StartsWith("https://github.com/", StringComparison.Ordinal) && !url.Contains("TODO", StringComparison.Ordinal);
        if (url.Contains("TODO_OWNER", StringComparison.Ordinal))
            expected.ShouldBeFalse();
    }
}

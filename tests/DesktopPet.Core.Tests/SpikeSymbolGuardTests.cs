using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 11 D-27 containment: the SPIKE_MULTIPET compile symbol exists only as a command-line define from
/// scripts/spike-multi-pets.ps1 and only gates code in LoopHost.cs, so it can never reach a Release build.
/// </summary>
public class SpikeSymbolGuardTests
{
    private const string Symbol = "SPIKE_MULTIPET";

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    private static bool IsBuildOutput(string file)
    {
        var sep = Path.DirectorySeparatorChar;
        return file.Contains(sep + "bin" + sep) || file.Contains(sep + "obj" + sep);
    }

    private static IEnumerable<string> Files(string sub, string pattern, SearchOption opt = SearchOption.AllDirectories)
    {
        var dir = Path.Combine(Root(), sub);
        if (!Directory.Exists(dir)) yield break;
        foreach (var f in Directory.EnumerateFiles(dir, pattern, opt))
            if (!IsBuildOutput(f)) yield return f;
    }

    [Fact]
    public void No_project_props_or_targets_file_defines_the_symbol()
    {
        var files = new List<string>();
        foreach (var sub in new[] { "src", "tools", "tests" })
            foreach (var pattern in new[] { "*.csproj", "*.props", "*.targets" })
                files.AddRange(Files(sub, pattern));
        foreach (var pattern in new[] { "*.csproj", "*.props", "*.targets", "*.sln", "global.json" })
            files.AddRange(Files("", pattern, SearchOption.TopDirectoryOnly));

        files.Count.ShouldBeGreaterThan(3);
        foreach (var f in files)
            File.ReadAllText(f).ShouldNotContain(Symbol, customMessage: Path.GetRelativePath(Root(), f));
    }

    [Fact]
    public void Conditional_is_used_only_in_LoopHost_and_every_if_has_an_endif()
    {
        var users = new List<string>();
        foreach (var f in Files("src", "*.cs"))
        {
            var text = File.ReadAllText(f);
            if (!text.Contains("#if " + Symbol, StringComparison.Ordinal)) continue;
            users.Add(Path.GetFileName(f));
            Regex.Matches(text, @"^\s*#if\b", RegexOptions.Multiline).Count
                .ShouldBe(Regex.Matches(text, @"^\s*#endif\b", RegexOptions.Multiline).Count);
        }
        users.ShouldBe(new[] { "LoopHost.cs" });
    }

    [Fact]
    public void Symbol_appears_nowhere_else_under_src()
    {
        foreach (var f in Files("src", "*.cs"))
        {
            if (Path.GetFileName(f) == "LoopHost.cs") continue;
            File.ReadAllText(f).ShouldNotContain(Symbol, customMessage: Path.GetRelativePath(Root(), f));
        }
    }

    [Fact]
    public void Spike_project_is_outside_the_solution_and_the_pack_script()
    {
        File.ReadAllText(Path.Combine(Root(), "DesktopPet.sln")).ShouldNotContain("MultiPetSpike");
        File.ReadAllText(Path.Combine(Root(), "scripts", "pack.ps1")).ShouldNotContain("MultiPetSpike");
    }

    [Fact]
    public void LoopHost_keeps_its_public_surface_and_the_counter_is_a_conditional_static()
    {
        var text = File.ReadAllText(Path.Combine(Root(), "src", "DesktopPet.Platform.Windows", "LoopHost.cs"));
        text.ShouldContain("public LoopHost(Action onTick, Action<Action> post)");
        text.ShouldContain("public void Schedule(TimeSpan? wait)");
        text.ShouldContain("public void Wake()");
        text.ShouldContain("public void Dispose()");
        Regex.IsMatch(text, @"#if SPIKE_MULTIPET\s+/// <summary>[^\n]*\s+public static long TimerFires;\s+#endif").ShouldBeTrue();
    }
}

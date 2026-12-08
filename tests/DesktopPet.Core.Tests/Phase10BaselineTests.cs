using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 10 wave-0 literal baselines (D-28). These literals were measured on 2026-11-07 against the then-current src and
/// must hold for the WHOLE of Phase 10. Only the UntilReactionBoundary absence fact is removed, by plan 10-11, which
/// replaces it with its own guard.
/// </summary>
public class Phase10BaselineTests
{
    private const int LoopHostConstructions = 1;       // `new LoopHost(` in PetController.cs
    private const int LoopScheduleCalls = 4;           // `_loop.Schedule(` in PetController.cs
    private const int PetControllerEnvReads = 4;       // Environment.GetEnvironmentVariable in PetController.cs
    private const int AppEnvReads = 9;                 // across src/DesktopPet.App
    private const int ExpressiveAnimationsTokens = 2;  // both inside ApplySettings
    private const string GoldenSha = "04f9b488e62c39561c830761f6b9e49037d1a92e9a43b20c31ec756a4f330cf4";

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

    private static string Controller() => PetSources.Controller();

    private static IEnumerable<string> SourceFiles(string sub)
    {
        var root = Path.Combine(FindRepoRoot(), "src", sub);
        var sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"));
    }

    private static int Count(string s, string token) => Regex.Matches(s, Regex.Escape(token)).Count;

    [Fact]
    public void Loop_host_and_schedule_counts_are_unchanged()
    {
        var src = Controller();
        Count(src, "new LoopHost(").ShouldBe(LoopHostConstructions);
        Count(src, "_loop.Schedule(").ShouldBe(LoopScheduleCalls);
    }

    [Fact]
    public void Environment_reads_are_unchanged()
    {
        Count(Controller(), "Environment.GetEnvironmentVariable").ShouldBe(PetControllerEnvReads);
        SourceFiles("DesktopPet.App").Sum(f => Count(File.ReadAllText(f), "Environment.GetEnvironmentVariable"))
            .ShouldBe(AppEnvReads);
    }

    [Fact]
    public void Expressive_animations_token_count_is_unchanged()
    {
        Count(Controller(), "ExpressiveAnimations").ShouldBe(ExpressiveAnimationsTokens);
    }

    [Fact]
    public void Pet_agent_golden_sha_and_wake_literal_are_unchanged()
    {
        var path = Path.Combine(FindRepoRoot(), "tests", "DesktopPet.Core.Tests", "golden", "pet-agent-trace.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        doc.RootElement.GetProperty("sha256").GetString().ShouldBe(GoldenSha);
        LoopWakeBaselineTests.Phase8RestingWakes.ShouldBe(3285);
    }

    [Fact]
    public void Click_outcome_timeline_burst_then_cooldown()
    {
        var c = new ClickReactions();
        ClickReactions.AnnoyedClicks.ShouldBe(4);
        ClickReactions.AnnoyedWindowSeconds.ShouldBe(3);
        ClickReactions.AnnoyedCooldownSeconds.ShouldBe(10);
        TimeSpan T(double s) => TimeSpan.FromSeconds(s);
        c.OnPlainClick(T(0)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(T(0.5)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(T(1.0)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(T(1.5)).ShouldBe(ClickOutcome.Annoyed);
        c.OnPlainClick(T(2.0)).ShouldBe(ClickOutcome.Pet); // inside the 10 s cooldown (until 11.5 s)
    }

    [Fact]
    public void Click_outcome_slow_clicks_never_annoy()
    {
        var c = new ClickReactions();
        foreach (var s in new[] { 0.0, 4.0, 8.0, 12.0 })
            c.OnPlainClick(TimeSpan.FromSeconds(s)).ShouldBe(ClickOutcome.Pet);
    }

    [Fact]
    public void Click_outcome_counter_restarts_from_zero_after_cooldown()
    {
        var c = new ClickReactions();
        TimeSpan T(double s) => TimeSpan.FromSeconds(s);
        foreach (var s in new[] { 0.0, 0.5, 1.0 }) c.OnPlainClick(T(s)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(T(1.5)).ShouldBe(ClickOutcome.Annoyed);
        // cooldown ended at 11.5 s; the counter starts again from zero at 12 s
        c.OnPlainClick(T(12.0)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(T(12.5)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(T(13.0)).ShouldBe(ClickOutcome.Pet);
        c.OnPlainClick(T(13.5)).ShouldBe(ClickOutcome.Annoyed);
    }

    // The 'UntilReactionBoundary is absent from src' fact was deleted deliberately by plan 10-11, which added the field
    // and replaced the fact with ReactionBoundaryGuardTests (exactly one occurrence, default branch only).
}

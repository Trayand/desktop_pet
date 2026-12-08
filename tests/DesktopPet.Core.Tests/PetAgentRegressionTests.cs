using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 9 D-15 golden trace of the Phase 8 PetAgent. The committed golden/pet-agent-trace.json was captured against the
/// UNMODIFIED agent (plan 09-07 Task 1) and must never be edited to make a test pass.
/// One-off capture step (already done): run these tests with the environment variable DESKTOPPET_GOLDEN_DUMP set to a
/// scratch file path; the test then writes the freshly computed JSON to THAT path (never to the golden file) and the
/// executor copied it to golden/pet-agent-trace.json. The tests themselves only read the committed file.
/// </summary>
public class PetAgentRegressionTests
{
    private const double Dt = 1.0 / 60.0;
    private const int Ticks = 108000; // 30 simulated minutes
    private const int Decimate = 3000;

    internal sealed record Trace(string Sha256, List<string> Samples, HashSet<AgentPhase> Phases);

    private static string GoldenPath([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "golden", "pet-agent-trace.json");

    /// <summary>Seeded scenario using only the public Phase 8 API. <paramref name="configure"/> runs once before tick 0.</summary>
    internal static Trace Run(Action<PetAgent>? configure = null)
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 12345);
        configure?.Invoke(agent);
        var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var samples = new List<string>();
        var phases = new HashSet<AgentPhase>();
        var bias = new NeedsBias(0, 0, 1, 1, 2, 2, 2, 1, 1);
        for (var i = 0; i < Ticks; i++)
        {
            var m = i % 9000;
            if (i == 1000) agent.SetBias(bias);
            if (m == 3000) agent.Hold();
            if (m == 3060) agent.Release(400, -300, true);
            if (m == 5000) agent.Stun(TimeSpan.FromSeconds(1.0), "happy");
            if (m == 6000) agent.Annoy(TimeSpan.FromSeconds(1.0), 1, TimeSpan.FromSeconds(2.0));
            if (m == 7000) agent.SetCursor(1, null);
            agent.Tick(Dt);
            var v = agent.View;
            var line = string.Create(CultureInfo.InvariantCulture,
                $"{(int)agent.Phase}|{Math.Round(sim.Cx, MidpointRounding.AwayFromZero):0}|{Math.Round(sim.FeetY, MidpointRounding.AwayFromZero):0}|{v.Anim}|{(v.FacingLeft ? 1 : 0)}");
            hash.AppendData(Encoding.UTF8.GetBytes(line + "\n"));
            phases.Add(agent.Phase);
            if (i % Decimate == 0) samples.Add(line);
        }
        return new Trace(Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(), samples, phases);
    }

    private static string ToJson(Trace t) => JsonSerializer.Serialize(
        new { sha256 = t.Sha256, ticks = Ticks, dt = "1/60", decimate = Decimate, samples = t.Samples },
        new JsonSerializerOptions { WriteIndented = true });

    private static string CommittedHash()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(GoldenPath()));
        return doc.RootElement.GetProperty("sha256").GetString()!;
    }

    private static void MaybeDump(Trace t)
    {
        var path = Environment.GetEnvironmentVariable("DESKTOPPET_GOLDEN_DUMP");
        if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, ToJson(t));
    }

    [Fact]
    public void Default_agent_reproduces_the_committed_golden_hash()
    {
        var t = Run();
        MaybeDump(t);
        t.Sha256.ShouldBe(CommittedHash());
    }

    [Fact]
    public void Expressive_disabled_reproduces_the_committed_golden_hash()
    {
        Run(a => a.ExpressiveEnabled = false).Sha256.ShouldBe(CommittedHash());
    }

    [Fact]
    public void Scenario_is_meaningful_and_deterministic()
    {
        var a = Run();
        var b = Run();
        b.Sha256.ShouldBe(a.Sha256);
        foreach (var p in new[] { AgentPhase.Walking, AgentPhase.Running, AgentPhase.Jumping, AgentPhase.Falling, AgentPhase.Stunned })
            a.Phases.ShouldContain(p);
        Regex64().IsMatch(CommittedHash()).ShouldBeTrue();
    }

    private static System.Text.RegularExpressions.Regex Regex64() => new("^[0-9a-f]{64}$");
}

using Xunit;
using DesktopPet.Core;
using DesktopPet.Core.Packs;
using Shouldly;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 10 D-16 tests for the additive PetAgent.Dodge (REACT-02). The dodge trace golden (added in the golden test below)
/// is for the NEW method only; the Phase 9 golden/pet-agent-trace.json (PetAgentRegressionTests) remains the proof that
/// existing agent behavior is unchanged.
/// </summary>
public class PetAgentDodgeTests
{
    private const double Dt = 1.0 / 60.0;

    private static BehaviorPlan IdlePlan() => new(Behavior.Idle, 0, 0, TimeSpan.FromSeconds(30));

    private static (PetAgent Agent, PetSimulation Sim) Settled(double scale = 1, double cx = 960, int seed = 1)
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), seed, cx, 1032, scale);
        agent.PlanOverride = _ => IdlePlan();
        agent.Reset();
        return (agent, sim);
    }

    private static string Snap(PetAgent a, PetSimulation s) =>
        $"{a.Phase}|{s.Cx:F3}|{s.FeetY:F3}|{a.View.Anim}|{a.View.FacingLeft}";

    [Theory]
    [InlineData(1.0, 1)]
    [InlineData(1.0, -1)]
    [InlineData(2.0, 1)]
    [InlineData(2.0, -1)]
    public void Dodge_runs_away_without_ever_showing_annoyed(double scale, int dir)
    {
        var (agent, sim) = Settled(scale);
        var startX = sim.Cx;
        agent.Dodge(dir, TimeSpan.FromSeconds(2)).ShouldBeTrue();
        var sawRunning = false;
        var runTicks = 0;
        var anims = new HashSet<string>();
        for (var i = 0; i < 60 * 5; i++)
        {
            agent.Tick(Dt);
            anims.Add(agent.View.Anim);
            if (agent.Phase == AgentPhase.Running)
            {
                sawRunning = true;
                runTicks++;
                agent.View.Anim.ShouldBe("run");
            }
        }
        sawRunning.ShouldBeTrue();
        anims.ShouldNotContain("annoyed");
        var moved = sim.Cx - startX;
        Math.Sign(moved).ShouldBe(dir);
        // Run time is capped at 2 s; the existing Annoy path adds ~7% easing overshoot, so allow 10% over 260 art px.
        Math.Abs(moved).ShouldBeLessThanOrEqualTo(260.0 * scale * 1.1);
        (runTicks * Dt).ShouldBeLessThanOrEqualTo(2.05);
        Math.Abs(moved).ShouldBeGreaterThan(20 * scale);
        agent.Phase.ShouldNotBe(AgentPhase.Running);
    }

    [Fact]
    public void Dodge_is_refused_with_no_state_change_when_held_falling_frozen_or_airborne()
    {
        var (held, hs) = Settled();
        held.Hold();
        var before = Snap(held, hs);
        held.Dodge(1, TimeSpan.FromSeconds(2)).ShouldBeFalse();
        Snap(held, hs).ShouldBe(before);

        var (frozen, fs) = Settled();
        frozen.SetFrozen(true);
        before = Snap(frozen, fs);
        frozen.Dodge(-1, TimeSpan.FromSeconds(2)).ShouldBeFalse();
        Snap(frozen, fs).ShouldBe(before);

        var (falling, ls) = PetAgentTests.Make(PetAgentTests.Single(), 2, 960, 400);
        falling.Phase.ShouldBe(AgentPhase.Falling);
        before = Snap(falling, ls);
        falling.Dodge(1, TimeSpan.FromSeconds(2)).ShouldBeFalse();
        Snap(falling, ls).ShouldBe(before);

        var (jumping, js) = Settled(1, 960, 3);
        var used = false;
        jumping.PlanOverride = _ => { if (used) return IdlePlan(); used = true; return new BehaviorPlan(Behavior.Jump, 1, 0, TimeSpan.Zero); };
        jumping.Reset();
        if (jumping.Phase == AgentPhase.Jumping)
        {
            before = Snap(jumping, js);
            jumping.Dodge(1, TimeSpan.FromSeconds(2)).ShouldBeFalse();
            Snap(jumping, js).ShouldBe(before);
        }
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(2.0)]
    public void Dodge_toward_a_wall_does_not_run(double scale)
    {
        var (agent, sim) = Settled(scale, 960);
        sim.Place(sim.BodyWidthPx / 2.0, 1032);
        agent.Tick(Dt);
        agent.Dodge(-1, TimeSpan.FromSeconds(2)).ShouldBeTrue();
        agent.Tick(Dt);
        agent.Phase.ShouldNotBe(AgentPhase.Running);
        var x = sim.Cx;
        Should.NotThrow(() => { for (var i = 0; i < 300; i++) agent.Tick(Dt); });
        sim.Cx.ShouldBeGreaterThanOrEqualTo(0);
        x.ShouldBeLessThan(sim.BodyWidthPx);
    }

    [Fact]
    public void Dodge_zero_or_negative_run_does_not_run()
    {
        var (agent, sim) = Settled();
        var x = sim.Cx;
        agent.Dodge(1, TimeSpan.FromSeconds(-5)).ShouldBeTrue();
        for (var i = 0; i < 120; i++) { agent.Tick(Dt); agent.Phase.ShouldNotBe(AgentPhase.Running); }
        sim.Cx.ShouldBe(x);
    }

    [Fact]
    public void Agent_holds_no_ClickReactions_reference()
    {
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
            | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        foreach (var f in typeof(PetAgent).GetFields(flags)) f.FieldType.ShouldNotBe(typeof(ClickReactions));
        foreach (var p in typeof(PetAgent).GetProperties(flags)) p.PropertyType.ShouldNotBe(typeof(ClickReactions));
    }

    [Fact]
    public void Second_dodge_during_the_run_is_allowed_and_continues_from_the_current_position()
    {
        var (agent, sim) = Settled();
        agent.Dodge(1, TimeSpan.FromSeconds(2)).ShouldBeTrue();
        for (var i = 0; i < 30; i++) agent.Tick(Dt);
        agent.Phase.ShouldBe(AgentPhase.Running);
        var mid = sim.Cx;
        mid.ShouldBeGreaterThan(960);
        agent.Dodge(-1, TimeSpan.FromSeconds(1)).ShouldBeTrue();
        agent.Phase.ShouldBe(AgentPhase.Stunned);
        sim.Cx.ShouldBe(mid); // restart is clean: position continues from where the first run left it
        agent.Tick(Dt);
        agent.Phase.ShouldBe(AgentPhase.Running);
        for (var i = 0; i < 200; i++) agent.Tick(Dt);
        sim.Cx.ShouldBeLessThan(mid);
    }

    // ----- Dodge trace golden (D-16). Captured once via DESKTOPPET_GOLDEN_DUMP (scratch path); tests only read the golden. -----

    private const int Ticks = 36000; // 10 simulated minutes
    private const int Decimate = 1000;

    private sealed record Trace(string Sha256, List<string> Samples, HashSet<AgentPhase> Phases);

    private static string GoldenPath([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "golden", "pet-agent-dodge-trace.json");

    private static Trace RunScenario()
    {
        var (agent, sim) = PetAgentTests.Make(PetAgentTests.Single(), 4242);
        var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        var samples = new List<string>();
        var phases = new HashSet<AgentPhase>();
        var dir = 1;
        for (var i = 0; i < Ticks; i++)
        {
            var m = i % 1800;
            if (m == 100 || m == 700 || m == 1300) { agent.Dodge(dir, TimeSpan.FromSeconds(2)); dir = -dir; }
            if (m == 160) agent.Dodge(dir, TimeSpan.FromSeconds(1.5)); // second dodge while the first run is active
            if (m == 400) agent.Hold();
            if (m == 460) agent.Release(300, -250, true);
            if (m == 900) agent.Stun(TimeSpan.FromSeconds(1.0), "happy");
            if (m == 1000) agent.Annoy(TimeSpan.FromSeconds(1.0), -1, TimeSpan.FromSeconds(2.0));
            agent.Tick(Dt);
            var v = agent.View;
            var line = string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"{(int)agent.Phase}|{Math.Round(sim.Cx, MidpointRounding.AwayFromZero):0}|{Math.Round(sim.FeetY, MidpointRounding.AwayFromZero):0}|{v.Anim}|{(v.FacingLeft ? 1 : 0)}");
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes(line + "\n"));
            phases.Add(agent.Phase);
            if (i % Decimate == 0) samples.Add(line);
        }
        return new Trace(Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(), samples, phases);
    }

    private static string CommittedHash()
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(GoldenPath()));
        return doc.RootElement.GetProperty("sha256").GetString()!;
    }

    [Fact]
    public void Dodge_trace_reproduces_the_committed_golden_and_is_deterministic()
    {
        var t = RunScenario();
        var dump = Environment.GetEnvironmentVariable("DESKTOPPET_GOLDEN_DUMP");
        if (!string.IsNullOrEmpty(dump))
            File.WriteAllText(dump, System.Text.Json.JsonSerializer.Serialize(
                new { sha256 = t.Sha256, ticks = Ticks, dt = "1/60", decimate = Decimate, samples = t.Samples },
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        RunScenario().Sha256.ShouldBe(t.Sha256);
        foreach (var p in new[] { AgentPhase.Running, AgentPhase.Stunned, AgentPhase.Walking, AgentPhase.Held })
            t.Phases.ShouldContain(p);
        new System.Text.RegularExpressions.Regex("^[0-9a-f]{64}$").IsMatch(CommittedHash()).ShouldBeTrue();
        t.Sha256.ShouldBe(CommittedHash());
    }

    private static LoadedPack PackOf(params string[] names)
    {
        var strips = names.ToDictionary(n => n, _ => 4);
        var anims = names.ToDictionary(n => n, n => new AnimationDef(n + ".png", 8));
        return new LoadedPack("dir", "p", new PackManifest(1, 64, 64, anims), false, strips);
    }

    [Fact]
    public void V1_pack_without_run_strip_falls_back_to_walk_and_the_dodge_still_moves()
    {
        var pack = PackOf("idle", "walk", "held");
        var (agent, sim) = Settled();
        var start = sim.Cx;
        agent.Dodge(1, TimeSpan.FromSeconds(2)).ShouldBeTrue();
        var running = false;
        for (var i = 0; i < 120; i++)
        {
            agent.Tick(Dt);
            if (agent.Phase == AgentPhase.Running)
            {
                running = true;
                var c = AnimationChains.For(pack, agent.View.Anim);
                c.Animation.ShouldBe("walk");
                c.FpsMultiplier.ShouldBe(AnimationChains.RunFpsMultiplier);
                AnimationChains.RunFpsMultiplier.ShouldBe(1.6);
            }
        }
        running.ShouldBeTrue();
        sim.Cx.ShouldBeGreaterThan(start + 20);

        var withRun = AnimationChains.For(PackOf("idle", "walk", "held", "run"), "run");
        withRun.Animation.ShouldBe("run");
        withRun.FpsMultiplier.ShouldBe(1.0);
    }
}

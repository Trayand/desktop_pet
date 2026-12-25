using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Plan 11-14 (D-10, D-11, D-12, D-30, D-34): pet-to-pet chase through the existing pipeline, one speaker for world
/// reactions and the greeting, and per-pet z-order on press. Where-held and wiring guards over the controller union.
/// </summary>
public sealed class MultiPetPlayGuardTests
{
    private static string Union() => PetSources.Controller();

    private static string AppFile(string name) =>
        File.ReadAllText(Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.App", name));

    private static string Body(string text, string signature) => ReactionWiringGuardTests.MethodBody(text, signature);

    private static int Count(string text, string token) => Regex.Matches(text, Regex.Escape(token)).Count;

    private const string PairSig = "private void UpdateChasePair(TimeSpan now)";

    // ---------------------------------------------------------------- Task 1: chase pair and rest

    [Fact]
    public void One_planner_pick_call_guarded_by_the_chase_setting()
    {
        var u = Union();
        Count(u, "ChasePairPlanner.Pick(").ShouldBe(1);
        Body(u, PairSig).ShouldContain("ChasePairPlanner.Pick(snaps, _chaseOn, now, _lastPairStart)");
    }

    [Fact]
    public void Pair_path_uses_target_arrival_and_the_agent_accessor_and_adds_no_pinned_or_forbidden_token()
    {
        var chase = AppFile("PetController.Chase.cs");
        chase.ShouldContain("ChasePairPlanner.TargetFor(");
        chase.ShouldContain("ChasePairPlanner.Arrived(");
        chase.ShouldContain("Agent.SetCursor(");
        chase.ShouldContain("Agent.SitFor(");
        foreach (var token in new[]
                 {
                     "Collide", "Push", "Stack", "SayTo", "_agent.SetCursor(", "new CursorTarget(", "NoteChaseStarted",
                     "FeedFeel(", "FullscreenNow(", "cur.Y", "_fsGate.IsHidden", "PrankOccluders", "_agent.SetOccluders(",
                     "ShowReaction(", "IdleProbe.", "DateTimeOffset.Now",
                 })
            chase.ShouldNotContain(token, Case.Sensitive, token);
        var u = Union();
        Count(u, "_agent.SetCursor(").ShouldBe(3);
        Count(u, "new CursorTarget(").ShouldBe(1);
        Count(u, "NoteChaseStarted").ShouldBe(2); // the two existing calls (_follow cooldown, _chasePlay), none from the pair path
    }

    [Fact]
    public void No_new_agent_phase_member_exists()
    {
        Enum.GetNames<AgentPhase>().ShouldBe(new[]
        {
            "Falling", "Resting", "Walking", "Running", "Jumping", "ClimbApproach", "Clinging", "Stunned", "Held", "Frozen", "Crouching",
            "FlyUp", "GlideDown", // ADR 0023 (flying)
            "WindowClimb", // ADR 0029 (window climb)
        });
    }

    [Fact]
    public void Chase_file_adds_no_schedule_loop_or_environment_read()
    {
        var chase = AppFile("PetController.Chase.cs");
        chase.ShouldNotContain("_loop.Schedule(");
        chase.ShouldNotContain("new LoopHost(");
        chase.ShouldNotContain("Environment.");
        chase.ShouldNotContain("new Timer(");
        chase.ShouldNotContain("DispatcherTimer");
    }

    [Fact]
    public void Pair_evaluation_returns_before_any_planner_call_with_fewer_than_two_pets()
    {
        var body = Body(Union(), PairSig);
        var early = body.IndexOf("if (_pets.Count < 2)", StringComparison.Ordinal);
        var pick = body.IndexOf("ChasePairPlanner.Pick(", StringComparison.Ordinal);
        early.ShouldBeGreaterThanOrEqualTo(0);
        pick.ShouldBeGreaterThan(early);
        body.Substring(early, pick - early).ShouldContain("return;");
    }

    [Fact]
    public void Pair_evaluation_runs_inside_the_one_tick_after_the_claim_pass()
    {
        var tick = Body(Union(), "private void Tick()");
        Count(tick, "UpdateChasePair(now)").ShouldBe(1);
        tick.IndexOf("UpdateClaims();", StringComparison.Ordinal).ShouldBeLessThan(tick.IndexOf("UpdateChasePair(now)", StringComparison.Ordinal));
        tick.IndexOf("UpdateChasePair(now)", StringComparison.Ordinal).ShouldBeLessThan(tick.IndexOf("p.Tick(now)", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- Task 2: speaker and z-order

    [Fact]
    public void ShowReaction_speaks_through_the_picker_speaker_and_keeps_its_pinned_tokens()
    {
        var u = Union();
        var body = Body(u, "private void ShowReaction(ReactionPlan plan, TimeSpan now)");
        body.ShouldContain("var speaker = SpeakerPet();");
        body.ShouldContain("speaker._expr.NoteReaction(plan.Kind)");
        body.ShouldContain("TryShowBubble(speaker, key, now, critical: false)");
        body.ShouldContain("speaker._fx.ShowEmote(");
        body.ShouldNotContain("critical: true");
        var speakerBody = Body(u, "private PetInstance SpeakerPet()");
        speakerBody.ShouldContain("PetPicker.Speaker(snaps, Primary._sim.Cx");
        Count(u, "new ReactionCoordinator(").ShouldBe(1);
        Count(u, "ShowReaction(").ShouldBe(5);
    }

    [Fact]
    public void Welcome_back_is_spoken_only_by_the_speaker_before_any_bubble_is_shown()
    {
        var body = Body(Union(), "private bool TryShowBubble(PetInstance p, BubbleKey key, TimeSpan now, bool critical)");
        var check = body.IndexOf("key == BubbleKey.WelcomeBack && !ReferenceEquals(p, SpeakerPet())", StringComparison.Ordinal);
        var show = body.IndexOf("_fx.TryBubble(", StringComparison.Ordinal);
        check.ShouldBeGreaterThanOrEqualTo(0);
        show.ShouldBeGreaterThan(check);
        body.Substring(check, 120).ShouldContain("return false;");
        Enum.GetNames<BubbleKey>().Length.ShouldBe(10);
    }

    [Fact]
    public void Press_and_drag_start_raise_only_the_own_window()
    {
        var input = AppFile("PetInstance.Input.cs");
        var raise = Body(input, "private void RaiseOwnWindow()");
        raise.ShouldContain("_window.ReassertTopmost();");
        raise.ShouldNotContain("foreach");
        raise.ShouldNotContain("_pets");
        Body(input, "private void OnDownCore(PxPoint cursor)").ShouldContain("RaiseOwnWindow();");
        var move = Body(input, "private void OnMoveCore(PxPoint cursor)");
        var started = move.IndexOf("if (u.JustStarted)", StringComparison.Ordinal);
        started.ShouldBeGreaterThanOrEqualTo(0);
        move.Substring(started, 120).ShouldContain("RaiseOwnWindow();");
        Count(input, "RaiseOwnWindow();").ShouldBe(2);
    }

    [Fact]
    public void No_new_native_method_or_pinvoke_for_z_order()
    {
        var root = PetSources.FindRepoRoot();
        var app = string.Concat(Directory.EnumerateFiles(Path.Combine(root, "src", "DesktopPet.App"), "*.cs", SearchOption.AllDirectories)
            .Select(File.ReadAllText));
        app.ShouldNotContain("DllImport");
        app.ShouldNotContain("LibraryImport");
        app.ShouldNotContain("SetWindowPos");
        app.ShouldNotContain("BringWindowToTop");
        app.ShouldNotContain("SetForegroundWindow");
    }

    [Fact]
    public void Real_cursor_chase_wins_over_a_pair()
    {
        var chase = AppFile("PetController.Chase.cs");
        chase.ShouldContain("Chasing: q.Agent.IsChasing || q._cursorPolling");
        Body(chase, "private void ContinuePair(TimeSpan now)").ShouldContain("chaser._cursorPolling");
    }
}

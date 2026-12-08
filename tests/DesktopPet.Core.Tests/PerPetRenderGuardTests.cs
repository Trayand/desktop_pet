using System.Text.RegularExpressions;
using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Plan 11-11b: every per-pet render and needs path is per pet. Where-held guards (the frame choice and present live in PetInstance,
/// the coordinator loops over the roster) plus Core tests that two pets' frame choice and needs advance independently.
/// </summary>
public sealed class PerPetRenderGuardTests
{
    private static string Controller() => PetSources.Controller();

    private static string AppFile(string name) =>
        File.ReadAllText(Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.App", name));

    private static string Body(string text, string signature) => ReactionWiringGuardTests.MethodBody(text, signature);

    private static int Count(string text, string token) => Regex.Matches(text, Regex.Escape(token)).Count;

    private static string InstanceText() =>
        string.Concat(PetSources.Files().Where(f => Path.GetFileName(f).StartsWith("PetInstance", StringComparison.Ordinal)).Select(File.ReadAllText));

    private const string FrameSig = "private (string Anim, int Index, bool Mirror, AnimationFrame? Frame, HoldKind Hold) CurrentFrame()";

    // ---------------------------------------------------------------- where-held guards

    [Fact]
    public void Frame_choice_and_present_are_defined_once_in_PetInstance_and_not_in_the_coordinator()
    {
        var ctl = AppFile("PetController.cs");
        ctl.ShouldNotContain("CurrentFrame(");
        ctl.ShouldNotContain("RestingIdleForBlend");
        ctl.ShouldNotContain("void PresentView(");
        ctl.ShouldNotContain("HostCurrentFrame");
        ctl.ShouldNotContain("HostPresentView");
        var inst = InstanceText();
        Count(inst, FrameSig).ShouldBe(1);
        Count(inst, "private bool RestingIdleForBlend(AgentView view)").ShouldBe(1);
        Count(inst, "internal void PresentView()").ShouldBe(1);
        Count(Controller(), FrameSig).ShouldBe(1); // the union's first (only) match holds the pinned body
    }

    [Fact]
    public void Frame_choice_bodies_read_only_the_pets_own_fields()
    {
        var u = Controller();
        foreach (var sig in new[] { FrameSig, "private bool RestingIdleForBlend(AgentView view)", "internal void PresentView()" })
        {
            var body = Body(u, sig);
            body.ShouldNotContain("Primary", Case.Sensitive, sig);
            body.ShouldNotContain("_host", Case.Sensitive, sig);
        }
        Body(u, FrameSig).ShouldContain("_blend.Update(_agent.Now, bv, _pack, _expr, _brokenAnims)");
        Body(u, "internal void PresentView()").ShouldContain("var (anim, index, mirror, _, _) = CurrentFrame();");
    }

    [Fact]
    public void Instance_files_never_name_Primary_in_code()
    {
        foreach (var line in InstanceText().Split('\n'))
        {
            var code = line.Contains("//", StringComparison.Ordinal) ? line[..line.IndexOf("//", StringComparison.Ordinal)] : line;
            code.ShouldNotContain("Primary", Case.Sensitive, line.Trim());
        }
    }

    [Fact]
    public void Needs_advance_for_every_pet_in_Tick_and_TickHidden_and_the_mode_is_per_pet()
    {
        var u = Controller();
        Count(Body(u, "private void Tick()"), "AdvanceAllNeeds();").ShouldBe(1);
        Count(Body(u, "private void TickHidden()"), "AdvanceAllNeeds();").ShouldBe(1);
        var all = Body(u, "private void AdvanceAllNeeds()");
        all.ShouldContain("foreach (var p in _pets)");
        all.ShouldContain("p._needs.Advance(utc);");
        all.ShouldContain("p._needsDirty = true;");
        Count(AppFile("PetController.cs"), "Primary._needs.Advance(").ShouldBe(1); // TryWriteState only (pet 0 is authoritative in state.json)
        var mode = Body(u, "private void ApplyNeedsMode()");
        mode.ShouldContain("foreach (var p in _pets)");
        mode.ShouldContain("p._paused || _pause.IsPaused || p._away.IsAway");
        mode.ShouldContain("p._needs.SetMode(utc, mode);");
        mode.ShouldNotContain("Primary");
    }

    [Fact]
    public void Needs_advance_keeps_its_order_ahead_of_the_save_check_in_Tick()
    {
        var body = Body(Controller(), "private void Tick()");
        var adv = body.IndexOf("AdvanceAllNeeds();", StringComparison.Ordinal);
        adv.ShouldBeGreaterThanOrEqualTo(0);
        adv.ShouldBeLessThan(body.IndexOf("NeedsSaveDelay()", StringComparison.Ordinal));
        adv.ShouldBeLessThan(body.IndexOf("var now = _proc.Elapsed;", StringComparison.Ordinal));
    }

    [Fact]
    public void Effects_bubbles_and_welcome_run_per_pet()
    {
        var u = Controller();
        Body(u, "private void TickEffects(TimeSpan now)").ShouldContain("foreach (var p in _pets) p.TickPetEffects(now);");
        foreach (var sig in new[] { "internal void TickPetEffects(TimeSpan now)", "private void AfterMainPresent(TimeSpan now)", "private TimeSpan? GrabClipDeadline()" })
            Body(u, sig).ShouldNotContain("Primary", Case.Sensitive, sig);
        var show = Body(u, "private bool TryShowBubble(PetInstance p, BubbleKey key, TimeSpan now, bool critical)");
        show.ShouldContain("p._fx.TryBubble(");
        show.ShouldContain("key == BubbleKey.WelcomeBack && !ReferenceEquals(p, SpeakerPet())"); // D-30
        show.ShouldNotContain("Primary");
        u.ShouldContain("private bool RoutineBubbleBlocked(PetInstance p)");
        Body(u, "private bool RoutineBubbleBlocked(PetInstance p)").ShouldNotContain("Primary");
        AppFile("PetInstance.Input.cs").ShouldContain("_host.HostTryShowBubble(this, key, now, critical)");
        AppFile("PetInstance.Input.cs").ShouldContain("_host.HostRoutineBubbleBlocked(this)");
    }

    [Fact]
    public void World_reactions_are_spoken_by_the_D12_speaker()
    {
        var u = Controller();
        var react = Body(u, "private void ShowReaction(ReactionPlan plan, TimeSpan now)");
        react.ShouldContain("var speaker = SpeakerPet();");
        react.ShouldContain("speaker._expr.NoteReaction(plan.Kind)");
        react.ShouldContain("speaker._fx.ShowEmote(");
        react.ShouldNotContain("Primary");
        Body(u, "private PetInstance SpeakerPet()").ShouldContain("PetPicker.Speaker(snaps");
        Body(u, "private ReactionGates ReactionGatesNow()").ShouldContain("var sp = SpeakerPet();");
    }

    [Fact]
    public void Scale_recovery_pause_and_follow_are_per_pet()
    {
        var u = Controller();
        foreach (var sig in new[]
        {
            "private void ApplyScale(PetInstance p, double scale, int size)", "private void RecoverIfInvalid(PetInstance p, bool animate)",
            "private void UpdateScaleFromAnchor(PetInstance p)", "private void FollowDesktopFor(PetInstance p)"
        })
        {
            var body = Body(u, sig);
            Regex.Replace(body, @"ReferenceEquals\(p, Primary\)", "").ShouldNotContain("Primary", Case.Sensitive, sig);
        }
        Body(u, "private void Revalidate(WorldEvent reason)").ShouldContain("RevalidatePet(q, reason)");
        var per = Body(u, "private void RevalidatePet(PetInstance p, WorldEvent reason)"); // Primary appears only in the pet-0-only save, ride and probe lines
        foreach (var t in new[] { "RecoverIfInvalid(p, animate: false)", "p._clock.Reset()", "ApplyScale(p, ", "p.PresentView()" }) per.ShouldContain(t);
        Body(u, "public void SetPaused(bool paused)").ShouldContain("foreach (var q in _pets) q._paused = paused;");
        Body(u, "private void FollowDesktopIfNeeded()").ShouldContain("foreach (var p in _pets) FollowDesktopFor(p);");
        Body(u, "private void ReassertTopmostOnce()").ShouldContain("foreach (var q in _pets)");
        Body(u, "private void RefreshWorld(string reason)").ShouldContain("foreach (var q in _pets) q._sim.SetWorld(_world);");
        Body(u, "private void EnterSystemPause(PauseReason reason)").ShouldContain("q._fx.HideAll(silentQuitAbort: true);");
    }

    [Fact]
    public void Pets_added_later_start_with_fresh_phase14_state_and_the_current_pause_and_settings()
    {
        var feel = AppFile("PetInstance.Feel.cs");
        foreach (var field in new[]
        {
            "internal readonly AwayState _away = new();", "internal readonly CursorFollow _follow = new();", "private readonly AwayReturn _awayReturn = new();",
            "private readonly IdleLadder _idleLadder = new();", "private readonly LookPolicy _lookPolicy = new();", "private readonly ChasePlay _chasePlay = new();",
        })
            feel.ShouldContain(field);
        InstanceText().ShouldNotContain("static AwayState");
        InstanceText().ShouldNotContain("static IdleLadder");
        var add = Body(AppFile("PetController.Roster.cs"), "public bool TryAddPet(out int id)");
        add.ShouldContain("pet._paused = Primary._paused;");
        add.ShouldContain("ApplyNeedsMode();");
        add.ShouldContain("_nextInputCheckAt = _proc.Elapsed;");
        add.ShouldContain("ApplySettings(current)");
        add.ShouldContain("ApplyConcealToNewPet(pet);");
        var build = Body(AppFile("PetController.Roster.cs"), "private PetInstance? BuildExtra(");
        build.ShouldContain("NeedsTracker.Restore(Needs.Initial, null, now"); // fresh needs, no copied state
        build.ShouldContain("updateIconPlay: static _ => { }"); // the one icon-play director stays with pet 0
        Count(Controller(), "updateIconPlay: UpdateIconPlay").ShouldBe(1);
    }

    // ---------------------------------------------------------------- two pets are independent (Core types the per-pet paths use)

    private static LoadedPack Pack(string name, IReadOnlyDictionary<string, int> strips)
    {
        var anims = strips.ToDictionary(k => k.Key, k => new AnimationDef(k.Key + ".png", 8));
        return new LoadedPack("dir", name, new PackManifest(2, 64, 64, anims), false, strips);
    }

    private static (string Anim, int Index) Choose(PetAgent agent, LoadedPack pack, ExpressionState expr, BlendDirector blend)
    {
        // The same pipeline as PetInstance.CurrentFrame, built from the Core pieces only.
        var view = agent.View;
        if (expr.Enabled && blend.Enabled
            && blend.Update(agent.Now, new BlendView(view.Anim, view.FacingLeft, view.Moving, false, view.AnimStart), pack, expr, null) is { } bf)
            return (bf.Animation, bf.Index);
        var choice = expr.Enabled
            ? expr.Resolve(pack, view.Anim, view.AnimStart, null) ?? AnimationChains.For(pack, view.Anim)
            : AnimationChains.For(pack, view.Anim);
        var count = pack.FrameCounts[choice.Animation];
        var f = AnimationPlayer.FrameAt(agent.Now - view.AnimStart, count, 8 * choice.FpsMultiplier, true);
        return (choice.Animation, f.Index);
    }

    [Fact]
    public void A_second_pets_frame_choice_does_not_follow_pet_zero()
    {
        var packA = Pack("a", new Dictionary<string, int> { ["idle"] = 4, ["walk"] = 4, ["held"] = 2, ["jump"] = 4 });
        var packB = Pack("b", new Dictionary<string, int> { ["idle"] = 6, ["walk"] = 4, ["held"] = 2, ["jump"] = 4 });
        var simA = PhysicsStepTests.Sim(PetAgentTests.Single(), 1);
        var simB = PhysicsStepTests.Sim(PetAgentTests.Single(), 1);
        simA.Place(500, 1032);
        simB.Place(700, 1032);
        var a = new PetAgent(simA, new BehaviorSelector(new Random(3)), new Random(4), restOnly: true);
        var b = new PetAgent(simB, new BehaviorSelector(new Random(3)), new Random(4), restOnly: true);
        var exprA = new ExpressionState(new Random(1)); var blendA = new BlendDirector(new Random(2));
        var exprB = new ExpressionState(new Random(1)); var blendB = new BlendDirector(new Random(2));

        Choose(a, packA, exprA, blendA).Anim.ShouldBe("idle");
        Choose(b, packB, exprB, blendB).Anim.ShouldBe("idle");

        b.Hold(); // only the second pet is picked up
        a.Tick(0.016);
        var chosenA = Choose(a, packA, exprA, blendA);
        var chosenB = Choose(b, packB, exprB, blendB);
        chosenA.Anim.ShouldBe("idle");
        chosenB.Anim.ShouldBe("held");
        a.View.Anim.ShouldNotBe(b.View.Anim);
        simA.Cx.ShouldBe(500);
        simB.Cx.ShouldBe(700);
    }

    [Fact]
    public void A_second_pets_expression_state_is_its_own()
    {
        var exprA = new ExpressionState(new Random(1)); exprA.SetEnabled(true);
        var exprB = new ExpressionState(new Random(1)); exprB.SetEnabled(true);
        var blendA = new BlendDirector(new Random(2)); blendA.SetEnabled(true);
        var blendB = new BlendDirector(new Random(2)); blendB.SetEnabled(false);
        exprB.NoteAnnoyed();
        exprA.Enabled.ShouldBeTrue();
        blendA.Enabled.ShouldBeTrue();
        blendB.Enabled.ShouldBeFalse(); // a per-pet director follows its own setting
        ReferenceEquals(exprA, exprB).ShouldBeFalse();
        var pack = Pack("p", new Dictionary<string, int> { ["idle"] = 4, ["walk"] = 4, ["held"] = 1, ["jump"] = 4 });
        var view = new BlendView("idle", false, false, true, TimeSpan.Zero);
        blendB.Update(TimeSpan.FromSeconds(1), view, pack, exprB, null).ShouldBeNull();
    }

    [Fact]
    public void A_second_pets_needs_advance_independently_of_pet_zero()
    {
        var t0 = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
        var primary = NeedsTracker.Restore(new Needs(80, 80, 80), null, t0, out _, out _, timeScale: 60);
        var second = NeedsTracker.Restore(Needs.Initial, null, t0, out _, out _, timeScale: 60);
        var startSecond = second.Current;

        // The coordinator pass (AdvanceAllNeeds) advances every tracker; a pass over pet 0 alone must not move pet 1.
        primary.Advance(t0.AddMinutes(10));
        second.Current.ShouldBe(startSecond);
        primary.Current.Hunger.ShouldBeLessThan(80);

        second.Advance(t0.AddMinutes(10));
        second.Current.Hunger.ShouldBeLessThan(startSecond.Hunger);

        // Each pet's mode is its own: a napping second pet decays slower than an awake pet 0 over the same span.
        var awake = NeedsTracker.Restore(new Needs(80, 80, 80), null, t0, out _, out _, timeScale: 60);
        var napping = NeedsTracker.Restore(new Needs(80, 80, 80), null, t0, out _, out _, timeScale: 60);
        napping.SetMode(t0, NeedsMode.Napping);
        awake.Advance(t0.AddMinutes(30));
        napping.Advance(t0.AddMinutes(30));
        napping.Current.Hunger.ShouldBeGreaterThan(awake.Current.Hunger);
    }
}

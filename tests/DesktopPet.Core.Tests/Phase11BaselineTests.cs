using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 11 wave-0 literal baselines (D-21, D-28, D-29..D-33). Measured 2026-12-06 against the post-Phase-15 source.
/// Counts are taken over the UNION of src/DesktopPet.App/PetController*.cs and PetInstance*.cs, so they are green both
/// before and after the wave-1 move. Every constant must hold through Phase 11: a change needs a ledger entry in
/// .planning/phases/11-multiple-pets/11-BASELINE.md. No count is a lower bound.
/// </summary>
public class Phase11BaselineTests
{
    // D-21: moved-token counts over the controller union. Must hold through Phase 11 (ledger entry required to change).
    private const int ExpressionStateFields = 1;      // D-21: ExpressionState _expr
    private const int ExpressionStateCtor = 1;        // D-21: new ExpressionState(
    private const int NoteThrownLanded = 1;           // D-21: _expr.NoteThrownLanded()
    private const int SetBias = 2;                    // D-21: _agent.SetBias(
    private const int SetDurationScale = 2;           // D-21: _agent.SetDurationScale(
    private const int BlendMembers = 5;               // D-21: _blend.
    private const int BlendField = 1;                 // D-21: BlendDirector _blend
    private const int ShowReaction = 5;               // D-21: ShowReaction(
    private const int PollTimeReaction = 3;           // D-21: PollTimeReaction(
    private const int GrabClipDeadlineTernary = 2;    // D-21: _expr.Enabled && !_paused ? GrabClipDeadline() : null
    private const int UntilEmotionExpiry = 3;         // D-21: UntilEmotionExpiry:
    private const int ExpressiveAnimations = 2;       // D-21: ExpressiveAnimations
    private const int ReactionCoordinatorCtor = 1;    // D-21: new ReactionCoordinator(
    private const int PrankStart = 1;                 // D-21: _prank.Start(
    private const int LoopHostCtor = 1;               // D-21: new LoopHost(
    private const int LoopSchedule = 4;               // D-21: _loop.Schedule(
    private const int PetWindowCreate = 1;            // D-21: PetWindow.Create
    private const int FrameCacheCtor = 2;             // D-21: new FrameCache(
    private const int PetAgentCtor = 1;               // D-21: new PetAgent(
    private const int ReactPollTime = 1;              // D-21: _react.PollTime(
    private const int ReactOnWindows = 1;             // D-21: _react.OnWindows(

    // D-29..D-33: Phase 14 and 15 tokens over the controller union. Must hold through Phase 11.
    private const int FullscreenNow = 4;              // D-21: FullscreenNow(
    private const int FeedFeel = 2;                   // D-21: FeedFeel(
    private const int FsGateIsHidden = 5;             // D-21: _fsGate.IsHidden
    private const int SetOccluders = 1;               // D-21: _agent.SetOccluders(
    private const int PrankOccluders = 3;             // D-21: PrankOccluders
    private const int IsClimbChase = 1;               // D-21: _agent.IsClimbChase
    private const int CurY = 1;                       // D-21: cur.Y
    private const int TryGetIdleMs = 2;               // D-21: IdleProbe.TryGetIdleMs(
    private const int CursorPos = 1;                  // D-21: IdleProbe.CursorPos(
    private const int DateTimeOffsetNow = 1;          // D-21: DateTimeOffset.Now
    private const int UpdateIconPlay = 3;             // D-21: UpdateIconPlay(
    private const int SetCursor = 3;                  // D-21: _agent.SetCursor(
    private const int CursorInputsCtor = 1;           // D-21: new CursorInputs(
    private const int FollowEvaluate = 1;             // D-21: _follow.Evaluate(
    private const int CursorTargetCtor = 1;           // D-21: new CursorTarget(
    private const int IsOccluder = 2;                 // D-21: WindowSurfaceFilter.IsOccluder(
    private const int AwayReturnOnReturn = 1;         // D-21: _awayReturn.OnReturn(
    private const int AwayReturnObserve = 1;          // D-21: _awayReturn.Observe(
    private const int PrankOnPanic = 1;               // D-21: _prank.OnPanic(
    private const int AwayReturnField = 1;            // D-21: AwayReturn _awayReturn
    private const int IdleLadderField = 1;            // D-21: IdleLadder _idleLadder
    private const int LookPolicyField = 1;            // D-21: LookPolicy _lookPolicy
    private const int ChasePlayField = 1;             // D-21: ChasePlay _chasePlay

    private const int ControllerEnvReads = 4;         // D-21: Environment.GetEnvironmentVariable, controller union
    private const int AppEnvReads = 9;                // D-21: across src/DesktopPet.App
    private const int SetWindowsHookExCount = 0;      // D-21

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

    private static string AppDir() => Path.Combine(FindRepoRoot(), "src", "DesktopPet.App");

    private static string ControllerUnion()
    {
        var files = Directory.EnumerateFiles(AppDir(), "*.cs", SearchOption.TopDirectoryOnly)
            .Where(f =>
            {
                var n = Path.GetFileName(f);
                return n.StartsWith("PetController", StringComparison.Ordinal)
                    || n.StartsWith("PetInstance", StringComparison.Ordinal);
            })
            .OrderBy(f => f, StringComparer.Ordinal);
        return string.Concat(files.Select(File.ReadAllText));
    }

    private static int Count(string s, string token) => Regex.Matches(s, Regex.Escape(token)).Count;

    [Fact]
    public void Moved_token_counts_hold_over_the_controller_union()
    {
        var u = ControllerUnion();
        Count(u, "ExpressionState _expr").ShouldBe(ExpressionStateFields);
        Count(u, "new ExpressionState(").ShouldBe(ExpressionStateCtor);
        Count(u, "_expr.NoteThrownLanded()").ShouldBe(NoteThrownLanded);
        Count(u, "_agent.SetBias(").ShouldBe(SetBias);
        Count(u, "_agent.SetDurationScale(").ShouldBe(SetDurationScale);
        Count(u, "_blend.").ShouldBe(BlendMembers);
        Count(u, "BlendDirector _blend").ShouldBe(BlendField);
        Count(u, "ShowReaction(").ShouldBe(ShowReaction);
        Count(u, "PollTimeReaction(").ShouldBe(PollTimeReaction);
        Count(u, "_expr.Enabled && !_paused ? GrabClipDeadline() : null").ShouldBe(GrabClipDeadlineTernary);
        Count(u, "UntilEmotionExpiry:").ShouldBe(UntilEmotionExpiry);
        Count(u, "ExpressiveAnimations").ShouldBe(ExpressiveAnimations);
        Count(u, "new ReactionCoordinator(").ShouldBe(ReactionCoordinatorCtor);
        Count(u, "_prank.Start(").ShouldBe(PrankStart);
        Count(u, "new LoopHost(").ShouldBe(LoopHostCtor);
        Count(u, "_loop.Schedule(").ShouldBe(LoopSchedule);
        Count(u, "PetWindow.Create").ShouldBe(PetWindowCreate);
        Count(u, "new FrameCache(").ShouldBe(FrameCacheCtor);
        Count(u, "new PetAgent(").ShouldBe(PetAgentCtor);
        Count(u, "_react.PollTime(").ShouldBe(ReactPollTime);
        Count(u, "_react.OnWindows(").ShouldBe(ReactOnWindows);
    }

    [Fact]
    public void Environment_reads_are_unchanged()
    {
        Count(ControllerUnion(), "Environment.GetEnvironmentVariable").ShouldBe(ControllerEnvReads);
        var sep = Path.DirectorySeparatorChar;
        Directory.EnumerateFiles(AppDir(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .Sum(f => Count(File.ReadAllText(f), "Environment.GetEnvironmentVariable"))
            .ShouldBe(AppEnvReads);
    }

    [Fact]
    public void No_low_level_hook_in_the_controller_union()
    {
        Count(ControllerUnion(), "SetWindowsHookEx").ShouldBe(SetWindowsHookExCount);
    }

    [Fact]
    public void Phase14_and_15_token_counts_hold_over_the_controller_union()
    {
        var u = ControllerUnion();
        Count(u, "FullscreenNow(").ShouldBe(FullscreenNow);
        Count(u, "FeedFeel(").ShouldBe(FeedFeel);
        Count(u, "_fsGate.IsHidden").ShouldBe(FsGateIsHidden);
        Count(u, "_agent.SetOccluders(").ShouldBe(SetOccluders);
        Count(u, "PrankOccluders").ShouldBe(PrankOccluders);
        Count(u, "_agent.IsClimbChase").ShouldBe(IsClimbChase);
        Count(u, "cur.Y").ShouldBe(CurY);
        Count(u, "IdleProbe.TryGetIdleMs(").ShouldBe(TryGetIdleMs);
        Count(u, "IdleProbe.CursorPos(").ShouldBe(CursorPos);
        Count(u, "DateTimeOffset.Now").ShouldBe(DateTimeOffsetNow);
        Count(u, "UpdateIconPlay(").ShouldBe(UpdateIconPlay);
        Count(u, "_agent.SetCursor(").ShouldBe(SetCursor);
        Count(u, "new CursorInputs(").ShouldBe(CursorInputsCtor);
        Count(u, "_follow.Evaluate(").ShouldBe(FollowEvaluate);
        Count(u, "new CursorTarget(").ShouldBe(CursorTargetCtor);
        Count(u, "WindowSurfaceFilter.IsOccluder(").ShouldBe(IsOccluder);
        Count(u, "_awayReturn.OnReturn(").ShouldBe(AwayReturnOnReturn);
        Count(u, "_awayReturn.Observe(").ShouldBe(AwayReturnObserve);
        Count(u, "_prank.OnPanic(").ShouldBe(PrankOnPanic);
        Count(u, "AwayReturn _awayReturn").ShouldBe(AwayReturnField);
        Count(u, "IdleLadder _idleLadder").ShouldBe(IdleLadderField);
        Count(u, "LookPolicy _lookPolicy").ShouldBe(LookPolicyField);
        Count(u, "ChasePlay _chasePlay").ShouldBe(ChasePlayField);
        Regex.Matches(u, @"^.*bool FullscreenNow\(\).*$", RegexOptions.Multiline).Count.ShouldBe(1);
    }

    // D-21 second assertion (plan 11-04a): where the tokens that moved in this plan are held.
    private static string? Held(string token) => PetSources.FileHolding(AppDir(), token);

    private static bool InInstance(string token) => Held(token)?.StartsWith("PetInstance", StringComparison.Ordinal) == true;

    [Fact]
    public void Moved_tokens_are_held_by_the_expected_files()
    {
        foreach (var t in new[] { "new LoopHost(", "_prank.Start(", "_prank.OnPanic(", "new ReactionCoordinator(", "WorldEventRaised +=", "SessionCodeObserved +=" })
            Held(t).ShouldBe("PetController.cs", t);
        foreach (var t in new[]
        {
            "ExpressionState _expr", "BlendDirector _blend", "new ExpressionState(", "new BlendDirector(", "PetWindow.Create(", "new PetAgent(",
            "private DodgeEligibility CaptureDodgeSnapshot()", "private bool TryDodge(PxPoint cursor)",
        })
            InInstance(t).ShouldBeTrue(t);
        var u = ControllerUnion();
        Count(u, "private DodgeEligibility CaptureDodgeSnapshot()").ShouldBe(1);
        Count(u, "private bool TryDodge(PxPoint cursor)").ShouldBe(1);
    }

    [Fact]
    public void World_broadcast_events_are_never_subscribed_by_a_pet_instance()
    {
        foreach (var f in PetSources.Files(AppDir()).Where(f => Path.GetFileName(f).StartsWith("PetInstance", StringComparison.Ordinal)))
        {
            var text = File.ReadAllText(f);
            text.ShouldNotContain("WorldEventRaised +=");
            text.ShouldNotContain("SessionCodeObserved +=");
        }
    }

    [Fact]
    public void Environment_reads_stay_in_the_controller_file()
    {
        Count(File.ReadAllText(Path.Combine(AppDir(), "PetController.cs")), "Environment.GetEnvironmentVariable").ShouldBe(ControllerEnvReads);
    }

    [Fact]
    public void First_public_Dispose_is_the_controller_and_stops_pranks_first()
    {
        var u = PetSources.Controller(AppDir());
        var at = u.IndexOf("public void Dispose()", StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0);
        PetSources.FileHolding(AppDir(), "public void Dispose()").ShouldBe("PetController.cs");
        var open = u.IndexOf('{', at);
        var depth = 0;
        var end = open;
        for (; end < u.Length; end++)
        {
            if (u[end] == '{') depth++;
            else if (u[end] == '}' && --depth == 0) break;
        }
        var body = u.Substring(open, end - open);
        var prank = body.IndexOf("_prank.Dispose()", StringComparison.Ordinal);
        var tracker = body.IndexOf("_tracker?.Dispose()", StringComparison.Ordinal);
        var window = body.IndexOf("_window.Dispose()", StringComparison.Ordinal);
        prank.ShouldBeGreaterThanOrEqualTo(0);
        prank.ShouldBeLessThan(tracker);
        tracker.ShouldBeLessThan(window);
    }

    // D-21 second assertion (plan 11-04b): where the tokens that moved in the second half are held, each signature exactly once.
    [Fact]
    public void Second_half_tokens_are_held_by_the_expected_files_and_signatures_are_unique()
    {
        var u = ControllerUnion();
        foreach (var t in new[]
        {
            "bool FullscreenNow()", "private void FeedFeel(", "private void PollInput(TimeSpan now)", "private void OnAwayExited(TimeSpan now)",
            "private void ScheduleNext()", "internal void RefreshPetSurfaces()", "private IReadOnlyList<PxRect> PrankOccluders()",
            "AwayReturn _awayReturn", "IdleLadder _idleLadder", "LookPolicy _lookPolicy", "ChasePlay _chasePlay", "_agent.SetOccluders(",
        })
        {
            InInstance(t).ShouldBeTrue(t);
            Count(u, t).ShouldBe(1, t);
        }
        foreach (var t in new[]
        {
            "private void PollInputAll(TimeSpan now)", "private void ScheduleAll()", "private void RefreshSurfaces()", "public void ApplySettings(AppSettingsFile s)",
            "private ReactionGates ReactionGatesNow()", "private void ShowReaction(ReactionPlan plan, TimeSpan now)", "private void Tick()",
            "public void Dispose()",
        })
        {
            Held(t).ShouldBe("PetController.cs", t);
            Count(u, t).ShouldBe(1, t);
        }
        // The coordinator has no ScheduleNext of its own (D-37a), and the wrappers exist next to the definitions.
        File.ReadAllText(Path.Combine(AppDir(), "PetController.cs")).ShouldNotContain("void ScheduleNext(");
        InInstance("internal void PollInputNow(TimeSpan now) => PollInput(now);").ShouldBeTrue();
        InInstance("internal void ScheduleNow() => ScheduleNext();").ShouldBeTrue();
    }

    [Fact]
    public void Catch_reschedules_stay_in_the_controller_file_and_the_loop_schedule_count_is_four()
    {
        var file = File.ReadAllText(Path.Combine(AppDir(), "PetController.cs"));
        Count(file, "_loop.Schedule(TimeSpan.FromMilliseconds(100))").ShouldBe(2);
        Count(ControllerUnion(), "_loop.Schedule(").ShouldBe(4);
    }

    private static string MethodBodyFrom(string text, int at)
    {
        var open = text.IndexOf('{', at);
        var depth = 0;
        var end = open;
        for (; end < text.Length; end++)
        {
            if (text[end] == '{') depth++;
            else if (text[end] == '}' && --depth == 0) break;
        }
        return text.Substring(open, end - open + 1);
    }

    // W5 (D-37f): no `return;` between any UpdateIconPlay call and the end of its method or the next catch.
    [Fact]
    public void Every_UpdateIconPlay_call_site_is_followed_by_no_return_before_the_method_end()
    {
        var calls = 0;
        var inInstanceTick = false;
        foreach (var f in PetSources.Files(AppDir()))
        {
            var text = File.ReadAllText(f).Replace("\r\n", "\n");
            var at = 0;
            while ((at = text.IndexOf("UpdateIconPlay(", at, StringComparison.Ordinal)) >= 0)
            {
                var lineStart = text.LastIndexOf('\n', at) + 1;
                var prefix = text[lineStart..at];
                var next = text.IndexOf("catch", at, StringComparison.Ordinal);
                var m = Regex.Match(text[at..], @"\n    \}");
                if (m.Success && (next < 0 || at + m.Index < next)) next = at + m.Index;
                if (!prefix.Contains("void ", StringComparison.Ordinal))
                {
                    calls++;
                    next.ShouldBeGreaterThan(at);
                    text[at..next].ShouldNotContain("return;", Case.Sensitive, Path.GetFileName(f));
                    if (Path.GetFileName(f).StartsWith("PetInstance", StringComparison.Ordinal)) inInstanceTick = true;
                }
                at += "UpdateIconPlay(".Length;
            }
        }
        calls.ShouldBe(2); // definition excluded: the PetInstance.Tick call and the AfterMainPresent call
        inInstanceTick.ShouldBeTrue();
    }

    [Fact]
    public void Coordinator_Tick_orders_the_global_steps_and_polls_input_once()
    {
        var text = File.ReadAllText(Path.Combine(AppDir(), "PetController.cs")).Replace("\r\n", "\n");
        var at = text.IndexOf("private void Tick()", StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0);
        var body = MethodBodyFrom(text, at);
        var now = body.IndexOf("var now = _proc.Elapsed;", StringComparison.Ordinal);
        var poll = body.IndexOf("PollTimeReaction(", StringComparison.Ordinal);
        var effects = body.IndexOf("TickEffects(", StringComparison.Ordinal);
        var battery = body.IndexOf("PollBatteryReaction(", StringComparison.Ordinal);
        now.ShouldBeGreaterThanOrEqualTo(0);
        now.ShouldBeLessThan(poll);
        poll.ShouldBeLessThan(effects);
        effects.ShouldBeLessThan(battery);
        Count(body, "PollInputAll(").ShouldBe(1);
        body.ShouldContain("if (now >= _nextInputCheckAt) PollInputAll(now);");
        body.ShouldContain("ReportFailure(\"Tick failed\"");
        body.ShouldContain("PumpPranks()");
    }
}

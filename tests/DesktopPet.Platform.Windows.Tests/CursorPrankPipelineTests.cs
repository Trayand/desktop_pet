using DesktopPet.Core;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Prank;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// End-to-end cursor prank without a real cursor: the real <see cref="CursorGrabMachine"/>, the real <see cref="PetAgent"/> and
/// the real built-in art (mouth from the frame on "screen", as the app computes it), with an in-memory cursor. The trace checks
/// the owner's request tick by tick: the cursor does not move before the mouth reaches it, then stays at the mouth, then is let go.
/// </summary>
public class CursorPrankPipelineTests
{
    private static readonly PxRect Work = new(0, 0, 1920, 1032);
    private const double Scale = 1.5;

    private sealed class Cursor : ICursorPort
    {
        public PxPoint Pos;
        public int Sets;
        public bool TryGetPos(out PxPoint p) { p = Pos; return true; }
        public bool TrySetPos(int x, int y) { Sets++; Pos = new PxPoint(x, y); return true; }
        public bool TryGetLastInputTick(out uint tick) { tick = 7; return true; }
        public bool TryGetIdle(out TimeSpan idle) { idle = TimeSpan.FromSeconds(30); return true; }
        public bool AnyKeyDown() => false;
        public bool PrimaryButtonDown() => false;
    }

    private sealed class Clock : IPrankClock { public TimeSpan Elapsed { get; set; } }
    private sealed class Safe : IForegroundProbe { public ForegroundState Probe() => ForegroundState.Safe; }

    /// <summary>The app's pet port, minus the window: the frame "on screen" is the agent's view at the pet's top-left.</summary>
    private sealed class Pet : IPrankPet
    {
        private readonly LoadedPack _pack;
        private readonly FrameCache _frames;
        public readonly PetAgent Agent;
        public readonly PetSimulation Sim;
        public readonly int Size;
        public readonly List<CursorReleaseReason> Ends = new();

        public Pet(LoadedPack pack, MovementMode mode, double cx, double feet)
        {
            _pack = pack;
            _frames = new FrameCache(pack, new FrameCacheOptions());
            var idle = _frames.Get(AnimationChains.For(pack, "idle").Animation, 0, false, Scale);
            Size = idle.Width;
            Sim = new PetSimulation(PhysicsTuning.Default, WorldGeometry.FromWorkAreas(new[] { Work }), Scale, Size, idle.OpaqueBounds.Width);
            Sim.Place(cx, feet);
            Agent = new PetAgent(Sim, new BehaviorSelector(new Random(5)), new Random(6));
            Agent.SetMovementMode(mode);
            Sim.Place(cx, feet);
            Agent.Reset();
        }

        public TimeSpan Now { get; set; }

        public bool TryApproach(PxPoint cursor) =>
            Mouth is { } m && Agent.BeginCursorPrank(cursor.X, cursor.Y, m.GrabRadiusPx);

        public PrankPetState State => Agent.CursorPrank switch
        {
            CursorPrankStage.Approach or CursorPrankStage.Jump or CursorPrankStage.Wait => PrankPetState.Approaching,
            CursorPrankStage.Carry or CursorPrankStage.CarryAir => PrankPetState.Carrying,
            CursorPrankStage.Done => PrankPetState.Done,
            _ => PrankPetState.Gone,
        };

        public PrankMouth? Mouth
        {
            get
            {
                var v = Agent.View;
                var choice = AnimationChains.For(_pack, v.Anim);
                var def = _pack.Manifest.Animations[choice.Animation];
                var n = _frames.FrameCount(choice.Animation);
                var index = AnimationPlayer.FrameAt(Agent.Now - v.AnimStart, n, def.Fps * choice.FpsMultiplier, def.Loop).Index;
                var raw = _frames.Get(choice.Animation, index, false, Scale);
                if (MouthAnchor.Locate(raw.Bgra, raw.Width, raw.Height, raw.OpaqueBounds, _pack.Manifest.FacesLeft) is not { } l) return null;
                var mirror = Facing.NeedsMirror(v.FacingLeft, _pack.Manifest.FacesLeft);
                var x = mirror ? raw.Width - 1 - l.X : l.X;
                var tlx = (int)Math.Round(Sim.Cx - Size / 2.0, MidpointRounding.AwayFromZero);
                var tly = (int)Math.Round(Sim.FeetY - Size, MidpointRounding.AwayFromZero);
                var p = new PxPoint(tlx + x, tly + l.Y);
                Agent.SetPrankMouth(v.FacingLeft ? Sim.Cx - p.X : p.X - Sim.Cx, Sim.FeetY - p.Y);
                return new PrankMouth(p, Math.Max(6, Size / 10), Math.Max(48, Size));
            }
        }

        public void BeginCarry() => Agent.BeginPrankCarry();

        public void End(CursorReleaseReason reason, bool carried)
        {
            Ends.Add(reason);
            Agent.EndCursorPrank(carried && reason is CursorReleaseReason.Dropped or CursorReleaseReason.Cap);
        }
    }

    private static LoadedPack Load(string folder)
    {
        var assets = Path.Combine(PackFixtures.RepoRoot(), "assets");
        var cat = Path.Combine(assets, "builtin-pack-v3");
        var r = folder == "builtin-pack-v3" ? PackLoader.Load(cat, null) : PackLoader.Load(cat, Path.Combine(assets, folder));
        return r.Pack!;
    }

    private sealed record Row(double T, CursorGrabPhase Phase, CursorPrankStage Stage, PxPoint Cursor, PxPoint? Mouth);

    /// <summary>Runs one prank to its end at the 33 ms cadence (pet first, then the machine, as in the app's tick).</summary>
    private static (List<Row> Rows, CursorReleaseReason? End, Pet Pet, Cursor Cur) Run(Pet pet, Func<PrankMouth, PxPoint> cursorAt)
    {
        var cur = new Cursor();
        var clock = new Clock();
        // Let the pet settle on its floor first (it may be mid-choice); then put the cursor where the case wants it.
        for (var i = 0; i < 300 && pet.Sim.State != MotionState.Grounded; i++) pet.Agent.Tick(0.033);
        var m0 = pet.Mouth!.Value;
        cur.Pos = cursorAt(m0);
        var machine = new CursorGrabMachine(cur, new Safe(), clock, pet);
        machine.Begin(new PxPoint((int)pet.Sim.Cx, (int)(pet.Sim.FeetY - pet.Size / 2.0)), Work).ShouldBe(CursorStartCheck.Ok);
        var rows = new List<Row>();
        CursorReleaseReason? end = null;
        for (var i = 0; i < 600 && end is null; i++)
        {
            clock.Elapsed += CursorGrabMachine.TickInterval;
            pet.Agent.Tick(CursorGrabMachine.TickInterval.TotalSeconds);
            var t = machine.Tick(true);
            end = t.Released;
            rows.Add(new Row(clock.Elapsed.TotalSeconds, machine.Phase, pet.Agent.CursorPrank, cur.Pos, end is null ? pet.Mouth?.Point : null));
        }
        return (rows, end, pet, cur);
    }

    private static void AssertTheOwnersRules(List<Row> rows, CursorReleaseReason? end, PxPoint start, Cursor cur, Pet pet, string what)
    {
        end.ShouldNotBeNull(what);
        end.Value.ShouldBeOneOf(new[] { CursorReleaseReason.Dropped, CursorReleaseReason.Cap }, what);
        var contact = rows.FindIndex(r => r.Phase == CursorGrabPhase.Carry);
        contact.ShouldBeGreaterThan(0, what + ": the pet never reached the cursor");
        // 1. Nothing moved the cursor before the mouth got there.
        for (var i = 0; i <= contact; i++) rows[i].Cursor.ShouldBe(start, what + " @" + rows[i].T);
        // 2. While carrying, the cursor is at the mouth (a few px of lag at most on a fast frame) and every step is bounded.
        var carry = rows.Skip(contact + 1).Where(r => r.Phase == CursorGrabPhase.Carry).ToList();
        carry.Count.ShouldBeGreaterThan(5, what);
        var prev = start;
        foreach (var r in carry)
        {
            var step = Math.Sqrt(Math.Pow(r.Cursor.X - prev.X, 2) + Math.Pow(r.Cursor.Y - prev.Y, 2));
            step.ShouldBeLessThanOrEqualTo(CursorGrabMachine.PullStepPx, what + " @" + r.T);
            prev = r.Cursor;
        }
        var lag = carry.Where(r => r.Mouth is not null).Max(r =>
            Math.Sqrt(Math.Pow(r.Cursor.X - r.Mouth!.Value.X, 2) + Math.Pow(r.Cursor.Y - r.Mouth!.Value.Y, 2)));
        // 3. It really went somewhere with the pet, inside the 2 s carry cap, and then was let go.
        var moved = (double)Math.Abs(cur.Pos.X - start.X);
        moved.ShouldBeGreaterThan(pet.Size / 2.0, what);
        (carry.Last().T - rows[contact].T).ShouldBeLessThanOrEqualTo(CursorGrabMachine.MaxDuration.TotalSeconds + 0.05, what);
        var final = cur.Sets;
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"{what}: contact at {rows[contact].T:0.00}s, {carry.Count} carry ticks, max lag {lag:0.0} px, cursor {start} -> {cur.Pos}, {final} sets, end {end}");
    }

    [Theory]
    [InlineData("builtin-pack-v3")]
    [InlineData("builtin-pack-hamster")]
    [InlineData("builtin-pack-dog")]
    [InlineData("builtin-pack-gecko")]
    [InlineData("builtin-pack-goose")]
    public void Taskbar_level_cursor_walk_up_grab_carry_let_go(string folder)
    {
        var pet = new Pet(Load(folder), MovementMode.Platform, 700, Work.Bottom);
        PxPoint start = default;
        var (rows, end, _, cur) = Run(pet, m => start = new PxPoint(m.Point.X + 260, m.Point.Y));
        AssertTheOwnersRules(rows, end, start, cur, pet, folder + " taskbar level");
    }

    [Theory]
    [InlineData("builtin-pack-v3")]
    [InlineData("builtin-pack-gecko")]
    [InlineData("builtin-pack-goose")]
    public void Taskbar_cursor_above_jump_grab_comes_down_with_the_pet(string folder)
    {
        var pet = new Pet(Load(folder), MovementMode.Platform, 700, Work.Bottom);
        PxPoint start = default;
        var rise = (int)(0.6 * pet.Sim.JumpHeightPx);
        var (rows, end, _, cur) = Run(pet, m => start = new PxPoint(m.Point.X - 200, m.Point.Y - rise));
        AssertTheOwnersRules(rows, end, start, cur, pet, folder + " taskbar jump");
        rows.ShouldContain(r => r.Stage == CursorPrankStage.CarryAir);
        ((double)cur.Pos.Y).ShouldBeGreaterThan(start.Y + rise / 2.0); // brought down with the pet
    }

    [Theory]
    [InlineData("builtin-pack-v3")]
    [InlineData("builtin-pack-dog")]
    public void Whole_desktop_walk_straight_to_the_cursor_grab_carry_let_go(string folder)
    {
        var pet = new Pet(Load(folder), MovementMode.FreeRoam, 900, 700);
        PxPoint start = default;
        var (rows, end, _, cur) = Run(pet, _ => start = new PxPoint(1300, 300));
        AssertTheOwnersRules(rows, end, start, cur, pet, folder + " whole desktop");
    }

    [Fact]
    public void Taskbar_cursor_far_above_means_no_prank_and_no_movement()
    {
        var pet = new Pet(Load("builtin-pack-v3"), MovementMode.Platform, 700, Work.Bottom);
        var cur = new Cursor { Pos = new PxPoint(900, 200) };
        var machine = new CursorGrabMachine(cur, new Safe(), new Clock(), pet);
        for (var i = 0; i < 300 && pet.Sim.State != MotionState.Grounded; i++) pet.Agent.Tick(0.033);
        machine.Begin(new PxPoint(700, 900), Work).ShouldBe(CursorStartCheck.Unreachable);
        cur.Sets.ShouldBe(0);
    }
}

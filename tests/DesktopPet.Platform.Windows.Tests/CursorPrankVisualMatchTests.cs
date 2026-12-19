using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Prank;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// ADR-0012: the cursor prank must keep matching the picture. The pet drags the cursor; the cursor never jumps or slides on its own.
/// Every built-in species, at the scales people use (100 % .. 200 % display scale with the 150 % pet size), at the app's 16 ms loop
/// and at a slow 33 ms loop: the real <see cref="CursorGrabMachine"/>, the real <see cref="PetAgent"/> with the species' traits, the
/// real decoded art with the variant the expressive renderer may pick, and an in-memory cursor. The mouth is taken from the frame
/// drawn this tick, as <c>PetInstance.PrankMouthNow</c> does.
/// </summary>
public class CursorPrankVisualMatchTests
{
    private static readonly PxRect Work = new(0, 0, 2560, 1400);

    public static readonly string[] Folders =
    {
        "builtin-pack-v3", "builtin-pack-hamster", "builtin-pack-dog", "builtin-pack-gecko", "builtin-pack-goose", "builtin-pack-pig",
        "builtin-pack-elephant", "builtin-pack-turtle", "builtin-pack-duck", "builtin-pack-rabbit", "builtin-pack-frog",
        "builtin-pack-penguin", "builtin-pack-owl", "builtin-pack-fox", "builtin-pack-redpanda", "builtin-pack-panda",
        "builtin-pack-monkey", "builtin-pack-capybara",
        "builtin-pack-hedgehog", "builtin-pack-sheep", "builtin-pack-otter", "builtin-pack-axolotl", "builtin-pack-dragon", "builtin-pack-snake",
    };

    private static readonly double[] Scales = { 1.0, 1.5, 2.25, 3.0 };
    private static readonly int[] TickMs = { 16, 33 };

    public static TheoryData<string, double, int> Cases()
    {
        var d = new TheoryData<string, double, int>();
        foreach (var f in Folders)
            foreach (var s in Scales)
                foreach (var t in TickMs) d.Add(f, s, t);
        return d;
    }

    internal static HouseGuest Species(string folder) =>
        folder == "builtin-pack-v3" ? HouseGuest.Cat : Enum.Parse<HouseGuest>(folder["builtin-pack-".Length..], ignoreCase: true);

    private static readonly Dictionary<string, LoadedPack> s_packs = new();

    internal static LoadedPack Load(string folder)
    {
        lock (s_packs)
        {
            if (s_packs.TryGetValue(folder, out var p)) return p;
            var assets = Path.Combine(PackFixtures.RepoRoot(), "assets");
            var cat = Path.Combine(assets, "builtin-pack-v3");
            var r = folder == "builtin-pack-v3" ? PackLoader.Load(cat, null) : PackLoader.Load(cat, Path.Combine(assets, folder));
            r.RejectedPackName.ShouldBeNull();
            return s_packs[folder] = r.Pack!;
        }
    }

    private sealed class Cursor : ICursorPort
    {
        public PxPoint Pos;
        public bool TryGetPos(out PxPoint p) { p = Pos; return true; }
        public bool TrySetPos(int x, int y) { Pos = new PxPoint(x, y); return true; }
        public bool TryGetLastInputTick(out uint tick) { tick = 7; return true; }
        public bool TryGetIdle(out TimeSpan idle) { idle = TimeSpan.FromSeconds(30); return true; }
        public bool AnyKeyDown() => false;
        public bool PrimaryButtonDown() => false;
    }

    private sealed class Clock : IPrankClock { public TimeSpan Elapsed { get; set; } }
    private sealed class Safe : IForegroundProbe { public ForegroundState Probe() => ForegroundState.Safe; }

    /// <summary>The app's pet port without the window (PetInstance.CursorPrank.cs): mouth from the frame drawn for the agent's view.</summary>
    private sealed class Pet : IPrankPet
    {
        private readonly LoadedPack _pack;
        private readonly FrameCache _frames;
        private readonly MouthBand _band;
        private readonly bool _expressive;
        private readonly VariantPicker _picker = new(new Random(3));
        private readonly Dictionary<string, (TimeSpan Start, AnimationChoice Choice)> _picks = new();
        private readonly Dictionary<(string, int), PxPoint?> _mouths = new();
        public readonly PetAgent Agent;
        public readonly PetSimulation Sim;
        public readonly int Size;
        public readonly double Scale;

        public Pet(string folder, double scale, MovementMode mode, double cx, double feet, bool expressive)
        {
            _pack = Load(folder);
            _frames = new FrameCache(_pack, new FrameCacheOptions());
            _band = MouthAnchor.BandFor(Species(folder));
            _expressive = expressive;
            Scale = scale;
            var idle = _frames.Get(AnimationChains.For(_pack, "idle").Animation, 0, false, scale);
            Size = idle.Width;
            Sim = new PetSimulation(PhysicsTuning.Default, WorldGeometry.FromWorkAreas(new[] { Work }), scale, Size, idle.OpaqueBounds.Width);
            Sim.Place(cx, feet);
            Agent = new PetAgent(Sim, new BehaviorSelector(new Random(5)), new Random(6));
            Agent.SetMovementMode(mode);
            Agent.SetSpecies(SpeciesTraits.For(Species(folder), 21)); // 21:00, the owl is awake
            Sim.Place(cx, feet);
            Agent.Reset();
        }

        public AnimationChoice Choice(AgentView v)
        {
            if (!_expressive) return AnimationChains.For(_pack, v.Anim);
            if (_picks.TryGetValue(v.Anim, out var c) && c.Start == v.AnimStart) return c.Choice;
            // The app's mood: whatever it is before the grab (neutral here), excited from the grab on (OnCursorPrankCarry).
            var mood = Agent.CursorPrank is CursorPrankStage.Carry or CursorPrankStage.CarryAir ? Emotion.Excited : Emotion.Neutral;
            var choice = AnimationChains.ForAction(_pack, v.Anim, mood, _picker) ?? AnimationChains.For(_pack, v.Anim);
            _picks[v.Anim] = (v.AnimStart, choice);
            return choice;
        }

        public (string Anim, int Index) Frame()
        {
            var v = Agent.View;
            var choice = Choice(v);
            var def = _pack.Manifest.Animations[choice.Animation];
            var n = _frames.FrameCount(choice.Animation);
            var index = choice.Hold switch
            {
                HoldKind.FirstFrame => 0,
                HoldKind.LastFrame => Math.Max(0, n - 1),
                _ => AnimationPlayer.FrameAt(Agent.Now - v.AnimStart, n, def.Fps * choice.FpsMultiplier, def.Loop).Index,
            };
            return (choice.Animation, index);
        }

        public bool TryApproach(PxPoint cursor) => Mouth is { } m && Agent.BeginCursorPrank(cursor.X, cursor.Y, m.GrabRadiusPx);

        public PrankPetState State => Agent.CursorPrank switch
        {
            CursorPrankStage.Approach or CursorPrankStage.Jump or CursorPrankStage.Wait => PrankPetState.Approaching,
            CursorPrankStage.Carry or CursorPrankStage.CarryAir => PrankPetState.Carrying,
            CursorPrankStage.Done => PrankPetState.Done,
            _ => PrankPetState.Gone,
        };

        private PxPoint? FrameMouth(string anim, int index)
        {
            if (_mouths.TryGetValue((anim, index), out var local)) return local;
            var raw = _frames.Get(anim, index, false, Scale);
            local = MouthAnchor.Locate(raw.Bgra, raw.Width, raw.Height, raw.OpaqueBounds, _pack.Manifest.FacesLeft, _band);
            return _mouths[(anim, index)] = local;
        }

        /// <summary>Where the frame is drawn (PetInstance.PrankPinned): the body's top-left plus the ADR-0018 pin.</summary>
        private PxPoint DrawnTopLeft
        {
            get
            {
                var (dx, dy) = Agent.PrankDrawOffset;
                return new PxPoint(Sim.TopLeft.X + (int)Math.Round(dx), Sim.TopLeft.Y + (int)Math.Round(dy));
            }
        }

        private PxPoint? SteadyMouth(string anim) =>
            MouthAnchor.Steady(Enumerable.Range(0, _frames.FrameCount(anim)).Select(i => FrameMouth(anim, i)));

        /// <summary>Draws this tick's frame: pins the mouth first, as PetInstance.PresentView does.</summary>
        public void Present()
        {
            var need = Agent.PrankPinNeeded;
            if (need == PrankPin.None) return;
            var (anim, index) = Frame();
            if ((need == PrankPin.Frame ? FrameMouth(anim, index) : SteadyMouth(anim)) is not { } l) return;
            var facingLeft = Agent.View.FacingLeft;
            var mirror = Facing.NeedsMirror(facingLeft, _pack.Manifest.FacesLeft);
            var x = Sim.TopLeft.X + (mirror ? Size - 1 - l.X : l.X);
            Agent.PinPrankMouth(facingLeft ? Sim.Cx - x : x - Sim.Cx, Sim.FeetY - (Sim.TopLeft.Y + l.Y));
        }

        private PxPoint? ToScreen(PxPoint? local)
        {
            if (local is not { } l) return null;
            var mirror = Facing.NeedsMirror(Agent.View.FacingLeft, _pack.Manifest.FacesLeft);
            var tl = DrawnTopLeft;
            return new PxPoint(tl.X + (mirror ? Size - 1 - l.X : l.X), tl.Y + l.Y);
        }

        /// <summary>The mouth drawn in this tick's frame (what the eye sees).</summary>
        public PxPoint? DrawnMouth { get { var (a, i) = Frame(); return ToScreen(FrameMouth(a, i)); } }

        public PrankMouth? Mouth
        {
            get
            {
                var v = Agent.View;
                var (anim, index) = Frame();
                var local = Agent.CursorPrank is CursorPrankStage.Carry or CursorPrankStage.CarryAir && Agent.PrankPinNeeded != PrankPin.Frame
                    ? SteadyMouth(anim)
                    : FrameMouth(anim, index);
                if (local is not { } l) return null;
                var mirror = Facing.NeedsMirror(v.FacingLeft, _pack.Manifest.FacesLeft);
                var x = mirror ? Size - 1 - l.X : l.X;
                var tl = DrawnTopLeft;
                var p = new PxPoint(tl.X + x, tl.Y + l.Y);
                Agent.SetPrankMouth(v.FacingLeft ? Sim.Cx - p.X : p.X - Sim.Cx, Sim.FeetY - p.Y);
                return new PrankMouth(p, Math.Max(6, Size / 10), Math.Max(48, Size));
            }
        }

        public void BeginCarry() => Agent.BeginPrankCarry();

        public void End(CursorReleaseReason reason, bool carried) =>
            Agent.EndCursorPrank(carried && reason is CursorReleaseReason.Dropped or CursorReleaseReason.Cap);
    }

    private sealed record Row(int Tick, CursorGrabPhase Phase, CursorPrankStage Stage, PxPoint Cursor, PxPoint? Mouth, PxPoint? Drawn,
        string Strip, string Frame);

    /// <summary>One prank, measured. Steps and lags are physical px; a "switch" is the tick the pet changed strip (idle to run, run to fall).</summary>
    internal sealed record Trace(string What, CursorReleaseReason? End, int Contact, double ContactGap, double MaxMouthStep,
        double MaxSwitch, double ContactStep, double MaxLag, double MaxDrawnDev, double Moved, int CarryTicks, bool MovedBeforeContact, string Worst,
        PxPoint Start, PxPoint? WaitMouth);

    /// <summary>Ticks after a strip switch in which the cursor may still be catching up (at most PullStepPx per tick).</summary>
    private const int SettleTicks = 4;

    private static Trace Run(Pet pet, int tickMs, Func<PxPoint, PxPoint> cursorAt, string what)
    {
        var dt = TimeSpan.FromMilliseconds(tickMs);
        // Let the pet settle first: the prank only starts on a grounded pet that is not already on its way up a wall (a keen
        // climber such as the monkey may set off for one straight away).
        for (var i = 0; i < 2000 && (pet.Sim.State != MotionState.Grounded || pet.Agent.Phase is not (AgentPhase.Resting or AgentPhase.Walking or AgentPhase.Running)); i++)
            pet.Agent.Tick(dt.TotalSeconds);
        var cur = new Cursor();
        var clock = new Clock();
        var start = cur.Pos = cursorAt(pet.Mouth!.Value.Point);
        var machine = new CursorGrabMachine(cur, new Safe(), clock, pet);
        var began = machine.Begin(new PxPoint((int)pet.Sim.Cx, (int)(pet.Sim.FeetY - pet.Size / 2.0)), Work);
        began.ShouldBe(CursorStartCheck.Ok, what);

        var rows = new List<Row>();
        CursorReleaseReason? end = null;
        for (var i = 0; i < 1000 && end is null; i++)
        {
            // The app's loop order: the pet steps and draws, then the prank machine reads the mouth of the frame just drawn.
            clock.Elapsed += dt;
            pet.Agent.Tick(dt.TotalSeconds);
            pet.Present();
            var f = pet.Frame();
            var mouth = pet.Mouth?.Point;
            var drawn = pet.DrawnMouth;
            var t = machine.Tick(true);
            end = t.Released;
            rows.Add(new Row(i, machine.Phase, pet.Agent.CursorPrank, cur.Pos, mouth, drawn, f.Anim, $"{f.Anim}[{f.Index}]"));
        }

        // ADR-0018: whatever shift the pet ends with eases out; it never stays drawn off its body.
        for (var i = 0; i < 2000 / tickMs; i++) pet.Agent.Tick(dt.TotalSeconds);
        pet.Agent.PrankPinActive.ShouldBeFalse(what + ": the pet stayed shifted");

        var contact = rows.FindIndex(r => r.Phase == CursorGrabPhase.Carry);
        var moved = rows.Take(Math.Max(0, contact)).Any(r => r.Cursor != start);
        double gap = double.NaN, maxStep = 0, maxSwitch = 0, maxLag = 0, maxDev = 0;
        var worst = "";
        var carry = 0;
        double contactStep = 0;
        if (contact >= 0)
        {
            var m0 = rows[contact].Mouth!.Value;
            gap = Dist(start, m0);
            // ADR-0018: the pose change at the grab must not move the mouth, neither the reported one nor the drawn one.
            if (contact + 1 < rows.Count && rows[contact + 1] is { Mouth: { } m1 } next)
            {
                contactStep = Dist(m0, m1);
                if (next.Drawn is { } d1 && rows[contact].Drawn is { } d0) contactStep = Math.Max(contactStep, Dist(d0, d1));
            }
            var sinceSwitch = 0; // the contact tick itself switches to the carry strip
            for (var i = contact + 1; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.Phase != CursorGrabPhase.Carry || r.Mouth is not { } m) break;
                carry++;
                var prev = rows[i - 1];
                var switched = prev.Strip != r.Strip || prev.Stage != r.Stage || i == contact + 1; // contact + 1: see ContactStep
                if (prev.Mouth is { } pm)
                {
                    var step = Dist(pm, m);
                    if (switched) maxSwitch = Math.Max(maxSwitch, step);
                    else if (step > maxStep)
                    {
                        maxStep = step;
                        worst = $"step {step:0.0} at tick {r.Tick} {prev.Frame}->{r.Frame} stage {r.Stage}";
                    }
                }
                sinceSwitch = switched ? 0 : sinceSwitch + 1;
                if (sinceSwitch >= SettleTicks)
                {
                    maxLag = Math.Max(maxLag, Dist(r.Cursor, m));
                    if (r.Drawn is { } d) maxDev = Math.Max(maxDev, Dist(r.Cursor, d));
                }
            }
        }
        // Where the mouth waited (or, for a missed jump, came closest): the probe for a second try.
        var waitMouth = rows.FirstOrDefault(r => r.Stage == CursorPrankStage.Wait)?.Mouth
            ?? rows.Where(r => r.Phase == CursorGrabPhase.Approach && r.Mouth is not null).OrderBy(r => Dist(r.Mouth!.Value, start)).FirstOrDefault()?.Mouth;
        return new Trace(what, end, contact, gap, maxStep, maxSwitch, contactStep, maxLag, maxDev, Math.Abs(cur.Pos.X - start.X), carry, moved, worst,
            start, waitMouth);
    }

    private static double Dist(PxPoint a, PxPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    /// <summary>
    /// How far the cursor may sit from the snout drawn in this very frame: the head bobs about the steady mouth by up to 9 art px
    /// in the liveliest run strips (dog, rabbit, frog), never less than 10 px.
    /// </summary>
    private static double DrawnSlack(Pet pet) => Math.Max(10, 9 * pet.Scale);

    private static void Log(Trace t, Pet pet) => TestContext.Current.TestOutputHelper?.WriteLine(
        $"{t.What}: end {t.End}, contact tick {t.Contact}, contact gap {t.ContactGap:0.0} px (grab radius {Math.Max(6, pet.Size / 10)}), " +
        $"{t.CarryTicks} carry ticks, max mouth step {t.MaxMouthStep:0.0} px, max strip switch {t.MaxSwitch:0.0} px, contact step {t.ContactStep:0.0} px, " +
        $"max cursor-mouth lag {t.MaxLag:0.0} px, max cursor-to-drawn-snout {t.MaxDrawnDev:0.0} px, moved {t.Moved} px. {t.Worst}");

    private static void AssertMatch(Trace t, Pet pet)
    {
        Log(t, pet);
        t.End.ShouldNotBeNull(t.What);
        t.Contact.ShouldBeGreaterThan(0, t.What + $": never reached the cursor (end {t.End})");
        t.End.Value.ShouldBeOneOf(new[] { CursorReleaseReason.Dropped, CursorReleaseReason.Cap }, t.What + ": the pet lost its grip");
        t.MovedBeforeContact.ShouldBeFalse(t.What + ": the cursor moved before the mouth got to it");
        // The grab: the mouth touched the cursor (swept: it may have passed through the grab zone during this tick), so the
        // cursor is at most the grab radius plus one bounded step from the mouth, never a snap from afar.
        t.ContactGap.ShouldBeLessThanOrEqualTo(Math.Max(6, pet.Size / 10) + CursorGrabMachine.PullStepPx, t.What);
        // The carry: the mouth never moves farther in one tick than the cursor may follow, so the cursor stays on it.
        t.MaxMouthStep.ShouldBeLessThanOrEqualTo(CursorGrabMachine.PullStepPx, t.What + ": " + t.Worst);
        // ADR-0018: at the grab itself the mouth stays where it met the cursor.
        t.ContactStep.ShouldBeLessThanOrEqualTo(CursorGrabMachine.PullStepPx, t.What + ": the grab moved the mouth");
        // A later pose change (the walk after a landing) is followed in at most SettleTicks bounded steps.
        // (At the grab the cat's jump moved its head 48 px at 225 % before ADR-0018.)
        t.MaxSwitch.ShouldBeLessThanOrEqualTo((SettleTicks + 1) * CursorGrabMachine.PullStepPx, t.What + ": a pose change outran the cursor");
        t.MaxLag.ShouldBeLessThanOrEqualTo(1.5, t.What + ": the cursor fell behind the mouth");
        t.MaxDrawnDev.ShouldBeLessThanOrEqualTo(DrawnSlack(pet), t.What + ": the cursor is off the snout on screen");
        t.CarryTicks.ShouldBeGreaterThan(5, t.What);
        t.Moved.ShouldBeGreaterThan(pet.Size / 2.0, t.What + ": the cursor was not really carried");
    }

    /// <summary>
    /// Runs the prank with the cursor where <paramref name="cursorAt"/> puts it. On the taskbar the pet cannot move its head up or
    /// down, so when the pose it waits in (an idle variant) holds the mouth higher or lower than the grab radius, it gives up
    /// without ever touching the cursor; that safe miss is checked, and the prank is then run again (same pet, same choices) with
    /// the cursor at that waiting mouth (up to three tries), which is the carry this test is about.
    /// </summary>
    private static void RunAndCheck(Func<Pet> make, int tickMs, Func<PxPoint, PxPoint> cursorAt, string what, bool mayMiss = false)
    {
        var pet = make();
        var t = Run(pet, tickMs, cursorAt, what);
        for (var probe = 1; probe <= 3 && t.Contact < 0 && t.End == CursorReleaseReason.PetGaveUp && t.WaitMouth is { } wm; probe++)
        {
            Log(t, pet);
            t.MovedBeforeContact.ShouldBeFalse(t.What + ": a missed grab moved the cursor");
            pet = make();
            t = Run(pet, tickMs, _ => wm, what + $" (cursor at the waiting mouth, try {probe})");
        }
        if (mayMiss && t.Contact < 0 && t.End == CursorReleaseReason.PetGaveUp)
        {
            // A known safe miss (see the caller): the pet gave up and the cursor never moved.
            Log(t, pet);
            t.MovedBeforeContact.ShouldBeFalse(t.What + ": a missed grab moved the cursor");
            return;
        }
        AssertMatch(t, pet);
    }

    /// <summary>
    /// Known safe miss, not a mismatch: on the taskbar at 100-150 % the penguin's expressive idle and jump poses hold its beak
    /// more than the 6-9 px grab radius away from where its walk pose lined it up, so it jumps or waits and gives up without
    /// touching the cursor. Its carries are checked with the base strips and at the larger scales.
    /// </summary>
    private static bool KnownSafeMiss(string folder, double scale, bool expressive) =>
        folder == "builtin-pack-penguin" && expressive && scale <= 1.5;

    [Theory]
    [MemberData(nameof(Cases))]
    public void Taskbar_carry_keeps_the_cursor_in_the_mouth(string folder, double scale, int tickMs)
    {
        foreach (var expressive in new[] { false, true })
            RunAndCheck(() => new Pet(folder, scale, MovementMode.Platform, 900, Work.Bottom, expressive), tickMs,
                m => new PxPoint(m.X + (int)(170 * scale), m.Y), $"{folder} x{scale} {tickMs}ms expressive={expressive} taskbar",
                KnownSafeMiss(folder, scale, expressive));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Whole_desktop_carry_keeps_the_cursor_in_the_mouth(string folder, double scale, int tickMs)
    {
        foreach (var expressive in new[] { false, true })
            RunAndCheck(() => new Pet(folder, scale, MovementMode.FreeRoam, 1200, 900, expressive), tickMs,
                m => new PxPoint(m.X - (int)(160 * scale), m.Y - (int)(90 * scale)), $"{folder} x{scale} {tickMs}ms expressive={expressive} whole desktop");
    }

    [Theory]
    [MemberData(nameof(JumpCases))]
    public void Taskbar_jump_grab_catches_the_cursor_and_floats_down_with_it(string folder, double scale, int tickMs)
    {
        var probe = new Pet(folder, scale, MovementMode.Platform, 900, Work.Bottom, expressive: false);
        var rise = (int)(0.6 * probe.Sim.JumpHeightPx);
        RunAndCheck(() => new Pet(folder, scale, MovementMode.Platform, 900, Work.Bottom, expressive: false), tickMs,
            m => new PxPoint(m.X - (int)(130 * scale), m.Y - rise), $"{folder} x{scale} {tickMs}ms jump");
    }

    public static TheoryData<string, double, int> JumpCases()
    {
        var d = new TheoryData<string, double, int>();
        foreach (var f in Folders)
            foreach (var s in new[] { 1.0, 2.25 })
                foreach (var t in TickMs) d.Add(f, s, t);
        return d;
    }
}



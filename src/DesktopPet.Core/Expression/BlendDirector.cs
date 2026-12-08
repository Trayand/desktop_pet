using DesktopPet.Core.Packs;

namespace DesktopPet.Core.Expression;

/// <summary>What the controller knows about the pet right now. AnimStart is in the same time base as the Update <c>now</c>.</summary>
public readonly record struct BlendView(string Anim, bool FacingLeft, bool Moving, bool RestingIdle, TimeSpan AnimStart);

/// <summary>A whole strip frame to show instead of the 09-10 path. Never pixels (D-14).</summary>
public readonly record struct BlendFrame(string Animation, int Index, TimeSpan UntilNext);

/// <summary>
/// LIFE-04 / LIFE-02 presentation director (D-08, D-14, D-15). Anticipation while the agent plays jump_ant, a landing settle
/// while it plays land or land_hard, a turn clip on a debounced facing flip while moving, and an idle fidget only while the
/// pet is resting-idle. One clip at a time; a clip whose art is missing is a deliberate no-op (null: the caller keeps its
/// current animation). Pure: time is an argument, randomness is the injected Random, no static state.
/// </summary>
public sealed class BlendDirector
{
    private enum Kind { Turn, Fidget }

    private readonly record struct Active(Kind Kind, IReadOnlyList<ClipStep> Steps, TimeSpan Start, TimeSpan Total);

    private static readonly string[] FidgetNames = { "fidget_look", "fidget_yawn", "fidget_stretch" };

    private readonly FidgetScheduler _fidgets;
    private TurnTracker _turns = new();
    private bool _needsReset = true;
    private Active? _active;
    private TimeSpan? _clipDue;
    private bool _restingIdle;
    private LoadedPack? _pack;
    private Func<string, (int FrameCount, double Fps)> _info = _ => (0, 0);

    public BlendDirector(Random rng) => _fidgets = new FidgetScheduler(rng ?? throw new ArgumentNullException(nameof(rng)));

    public bool Enabled { get; private set; }

    /// <summary>Live toggle. Any change forgets the running clip and the turn history; enabling arms the fidget timer on the next Update.</summary>
    public void SetEnabled(bool on)
    {
        if (on == Enabled) return;
        Enabled = on;
        _active = null;
        _clipDue = null;
        _restingIdle = false;
        _turns = new TurnTracker();
        _needsReset = true;
    }

    public BlendFrame? Update(TimeSpan now, BlendView view, LoadedPack pack, ExpressionState expr, IReadOnlySet<string>? broken)
    {
        _clipDue = null;
        _restingIdle = false;
        if (!Enabled) return null;
        if (!ReferenceEquals(pack, _pack))
        {
            _pack = pack;
            _active = null;
            _info = anim => (pack.FrameCounts.TryGetValue(anim, out var n) ? n : 0,
                pack.Manifest.Animations.TryGetValue(anim, out var d) ? d.Fps : 0);
        }
        if (_needsReset)
        {
            _fidgets.Reset(now);
            _needsReset = false;
        }
        _restingIdle = view.RestingIdle && !view.Moving;

        var turned = _turns.Observe(view.FacingLeft, view.Moving, now);

        // Priority 1: clips tied to the agent's own animation (stateless: derived from AnimStart).
        if (view.Anim is "jump_ant" or "land" or "land_hard")
        {
            _active = null;
            var steps = ChoiceSteps(view.Anim, view.AnimStart, pack, expr, broken, out _);
            if (steps is null) return null;
            return Emit(ClipSequencer.At(steps, now - view.AnimStart, _info), now);
        }

        // Priority 2: a turn replaces whatever idle clip was running.
        if (turned)
        {
            var steps = ChoiceSteps("turn", now, pack, expr, broken, out _);
            if (steps is not null)
                _active = new Active(Kind.Turn, steps, now, ClipSequencer.TotalDuration(steps));
        }

        if (_active is { } a)
        {
            var elapsed = now - a.Start;
            if ((a.Kind == Kind.Fidget && !_restingIdle) || elapsed >= a.Total || elapsed < TimeSpan.Zero)
                _active = null;
            else
                return Emit(ClipSequencer.At(a.Steps, elapsed, _info), now);
        }

        // Priority 3: fidget, Idle state only, and only when the scheduler says it is due.
        if (_restingIdle && _fidgets.UntilNext(now) is { } until && until <= TimeSpan.Zero)
        {
            var available = new List<string>(FidgetNames.Length);
            foreach (var name in FidgetNames)
                if (ChoiceSteps(name, now, pack, expr, broken, out _) is not null) available.Add(name);

            var pick = _fidgets.TryStart(now, restingIdle: true, expressive: true, available);
            if (pick is not null && ChoiceSteps(pick, now, pack, expr, broken, out var natural) is { } steps)
            {
                _active = new Active(Kind.Fidget, steps, now, ClipSequencer.TotalDuration(steps));
                return Emit(ClipSequencer.At(steps, TimeSpan.Zero, _info), now);
            }
        }
        return null;
    }

    /// <summary>Time until the running clip shows its next frame, or null when no clip runs.</summary>
    public TimeSpan? UntilClip(TimeSpan now)
        => Enabled && _clipDue is { } d ? (d > now ? d - now : TimeSpan.Zero) : null;

    /// <summary>Time until the next fidget is due; null unless the pet is resting-idle.</summary>
    public TimeSpan? UntilFidget(TimeSpan now)
        => Enabled && _restingIdle ? _fidgets.UntilNext(now) : null;

    private BlendFrame? Emit(ClipPose pose, TimeSpan now)
    {
        if (!pose.Finished && pose.UntilNext > TimeSpan.Zero) _clipDue = now + pose.UntilNext;
        return new BlendFrame(pose.Animation, pose.Index, pose.Finished ? TimeSpan.Zero : pose.UntilNext);
    }

    /// <summary>Resolves the action through ExpressionState (ForAction) and builds its plan; null when there is no real art.</summary>
    private IReadOnlyList<ClipStep>? ChoiceSteps(string action, TimeSpan pickStart, LoadedPack pack, ExpressionState expr,
        IReadOnlySet<string>? broken, out double naturalSeconds)
    {
        naturalSeconds = 0;
        var choice = expr.Resolve(pack, action, pickStart, broken);
        // Fallback choices (idle for land, a held jump for jump_ant) are the Phase 8 look: no surprise animation.
        if (choice is not { Hold: HoldKind.None } c || c.Animation == "idle" || !pack.Manifest.Animations.ContainsKey(c.Animation))
            return null;

        var (count, fps) = _info(c.Animation);
        if (count <= 0 || fps <= 0 || double.IsNaN(fps) || double.IsInfinity(fps)) return null;
        naturalSeconds = count / fps;
        return action switch
        {
            "jump_ant" => ClipPlans.Anticipation(c.Animation, PetAgent.PreJumpSeconds),
            "land" or "land_hard" => ClipPlans.Landing(c.Animation, PetAgent.StunSeconds),
            "turn" => ClipPlans.Turn(c.Animation),
            _ => ClipPlans.Fidget(c.Animation, naturalSeconds),
        };
    }
}

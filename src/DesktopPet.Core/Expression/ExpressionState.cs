using DesktopPet.Core.Packs;
using DesktopPet.Core.Playful;

namespace DesktopPet.Core.Expression;

/// <summary>
/// Per-pet holder of the <see cref="EmotionModel"/>, the <see cref="VariantPicker"/> and the cached variant picks
/// (D-26: an ordinary instance, no static state). Time is always an argument; the only randomness enters through the
/// constructor. While <see cref="Enabled"/> is false (D-03) it reproduces Phase 8: Current is Neutral, Bias is
/// <c>activity.Apply(raw)</c>, IdleScale is the activity scale, and Resolve returns null so the caller uses
/// <see cref="AnimationChains.For"/>. Note* calls are one-shots consumed by the next <see cref="Step"/>.
/// </summary>
public sealed class ExpressionState
{
    private readonly VariantPicker _picker;
    private EmotionModel _model = new();

    // One-shot notes, consumed by the next Step.
    private bool _petted, _annoyed, _eat, _play, _hover, _thrownLanded, _awayLongPending;
    private bool _dodged, _reactionHappy, _reactionCurious;
    private Emotion? _reactionMood;
    private double _landing;

    // Level state.
    private int _lookDirection;
    private bool _held;
    private TimeSpan _heldFor;
    private TimeSpan? _awayEnteredAt;
    private TimeSpan? _nearSince;

    // Variant cache: latest pick per action, valid for one (animStart, pack). Bounded by the closed action set.
    private readonly Dictionary<string, (TimeSpan Start, AnimationChoice? Choice)> _picks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _animAction = new(StringComparer.Ordinal);
    private LoadedPack? _cachePack;

    // LIFE-03 held picks: keyed by action, valid for one (holdStart, pack); remembers the emotion at pick time.
    private readonly Dictionary<string, (TimeSpan Start, Emotion Emotion, AnimationChoice? Choice)> _heldPicks = new(StringComparer.Ordinal);
    private LoadedPack? _heldPack;

    public ExpressionState(Random rng)
    {
        _picker = new VariantPicker(rng ?? throw new ArgumentNullException(nameof(rng)));
    }

    public bool Enabled { get; private set; }

    public Emotion Current => Enabled ? _model.Current : Emotion.Neutral;

    /// <summary>Live toggle. Turning it off resets to Neutral at once and clears all picks and pending notes.</summary>
    public void SetEnabled(bool enabled)
    {
        if (enabled == Enabled) return;
        Enabled = enabled;
        _model = new EmotionModel();
        ClearNotes();
        _picks.Clear();
        _animAction.Clear();
        _cachePack = null;
        _heldPicks.Clear();
        _heldPack = null;
    }

    private void ClearNotes()
    {
        _petted = _annoyed = _eat = _play = _hover = _thrownLanded = _awayLongPending = false;
        _dodged = _reactionHappy = _reactionCurious = false;
        _reactionMood = null;
        _landing = 0;
        _lookDirection = 0;
        _held = false;
        _heldFor = TimeSpan.Zero;
        _awayEnteredAt = null;
        _nearSince = null;
    }

    public void Step(Needs needs, bool isAway, TimeSpan now)
    {
        if (!Enabled) return;

        var near = _lookDirection != 0 || _hover;
        if (near) _nearSince ??= now; else _nearSince = null;
        var nearFor = _nearSince is { } since ? now - since : TimeSpan.Zero;

        if (_reactionCurious && nearFor < ExpressionTuning.CuriousNearFor) nearFor = ExpressionTuning.CuriousNearFor;

        var inputs = new EmotionInputs(
            Needs: needs,
            IsAway: isAway,
            AwayLong: _awayLongPending,
            Held: _held,
            HeldFor: _heldFor,
            LandingImpactArt: _landing,
            AnnoyedNow: _annoyed,
            PettedRecently: _petted || _reactionHappy,
            ChaseActive: false,
            CursorNear: near || _reactionCurious,
            CursorNearFor: nearFor,
            PlayArrived: _play || _dodged,
            EatCompleted: _eat,
            ThrownLanded: _thrownLanded);
        if (_reactionMood is { } mood) _model.NoteReactionMood(mood, now);
        _model.Step(inputs, now);

        _petted = _annoyed = _eat = _play = _hover = _thrownLanded = _awayLongPending = false;
        _dodged = _reactionHappy = _reactionCurious = false;
        _reactionMood = null;
        _landing = 0;
    }

    /// <summary>D-24: emotion composed BEFORE the activity profile. Disabled: exactly <c>activity.Apply(raw)</c>.</summary>
    public NeedsBias Bias(NeedsBias raw, ActivityProfile activity) =>
        Enabled ? activity.Apply(EmotionBias.Apply(raw, _model.Current)) : activity.Apply(raw);

    public double IdleScale(ActivityProfile activity) =>
        Enabled ? activity.IdleDurationScale * EmotionBias.IdleScale(_model.Current) : activity.IdleDurationScale;

    public void NotePetted() { if (Enabled) _petted = true; }
    public void NoteAnnoyed() { if (Enabled) _annoyed = true; }
    public void NoteEatCompleted() { if (Enabled) _eat = true; }
    public void NotePlayArrived() { if (Enabled) _play = true; }
    /// <summary>D-05: a dodge makes the pet transiently Excited via the PlayArrived path. No-op while disabled.</summary>
    public void NoteDodged() { if (Enabled) _dodged = true; }

    /// <summary>D-19: maps a reaction kind to a transient mood. No-op while disabled.</summary>
    public void NoteReaction(ReactionKind kind)
    {
        if (!Enabled) return;
        switch (kind)
        {
            case ReactionKind.MorningGreeting: _reactionHappy = true; break;
            case ReactionKind.WindowBurst:
            case ReactionKind.WindowClosed: _reactionCurious = true; break;
            case ReactionKind.NightGreeting: _reactionMood = Emotion.Sleepy; break;
            case ReactionKind.LowBattery: _reactionMood = Emotion.Sad; break;
        }
    }

    /// <summary>Phase 14: timed mood overlay (greeting, pounce, invite, drowsy). Applies at once; no-op while disabled.</summary>
    public void NoteMood(Emotion mood, TimeSpan now, TimeSpan ttl) { if (Enabled) _model.NoteTimedMood(mood, now, ttl); }

    public void ClearMood(Emotion mood) { if (Enabled) _model.ClearTimedMood(mood); }

    public void NoteHover() { if (Enabled) _hover = true; }
    public void NoteLook(int lookDirection) { if (Enabled) _lookDirection = lookDirection; }

    public void NoteAwayEntered(TimeSpan now) { if (Enabled) _awayEnteredAt = now; }

    public void NoteAwayExited(TimeSpan now)
    {
        if (!Enabled) return;
        if (_awayEnteredAt is { } entered && now - entered >= ExpressionTuning.LonelyAwayMin) _awayLongPending = true;
        _awayEnteredAt = null;
    }

    public void NoteLanding(double impactArt)
    {
        if (Enabled && double.IsFinite(impactArt) && impactArt > _landing) _landing = impactArt;
    }

    public void NoteThrownLanded() { if (Enabled) _thrownLanded = true; }

    public void NoteHeld(bool held, TimeSpan heldFor)
    {
        if (!Enabled) return;
        _held = held;
        _heldFor = held ? heldFor : TimeSpan.Zero;
    }

    /// <summary>
    /// LIFE-02: the variant for an action, chosen once per (action, animStart) so it does not flicker per tick.
    /// Null while disabled (use <see cref="AnimationChains.For"/>) or when the action has no v2 entry.
    /// A cached pick whose animation has since been marked broken is picked again.
    /// </summary>
    public AnimationChoice? Resolve(LoadedPack pack, string action, TimeSpan animStart, IReadOnlySet<string>? broken)
    {
        if (!Enabled) return null;
        if (!ReferenceEquals(pack, _cachePack))
        {
            _picks.Clear();
            _animAction.Clear();
            _cachePack = pack;
        }
        if (_picks.TryGetValue(action, out var cached) && cached.Start == animStart
            && (cached.Choice is not { } c || broken is null || !broken.Contains(c.Animation)))
            return cached.Choice;

        var choice = AnimationChains.ForAction(pack, action, _model.Current, _picker, broken);
        _picks[action] = (animStart, choice);
        if (choice is { } picked) _animAction[picked.Animation] = action;
        return choice;
    }

    /// <summary>
    /// LIFE-03: the grab-family variant for the current hold. Like <see cref="Resolve"/> but keyed by the hold start; the one
    /// exception to "mood changes apply at the next action start" is a change TO Scared mid-hold, which re-picks at once.
    /// Null while disabled or when the action is outside the closed set.
    /// </summary>
    public AnimationChoice? ResolveHeld(LoadedPack pack, string action, TimeSpan holdStart, IReadOnlySet<string>? broken)
    {
        if (!Enabled) return null;
        if (!ReferenceEquals(pack, _heldPack))
        {
            _heldPicks.Clear();
            _heldPack = pack;
        }
        var emotion = _model.Current;
        if (_heldPicks.TryGetValue(action, out var cached) && cached.Start == holdStart
            && (cached.Emotion == emotion || emotion != Emotion.Scared)
            && (cached.Choice is not { } c || broken is null || !broken.Contains(c.Animation)))
            return cached.Choice;

        var choice = AnimationChains.ForAction(pack, action, emotion, _picker, broken);
        _heldPicks[action] = (holdStart, emotion, choice);
        if (choice is { } picked) _animAction[picked.Animation] = action;
        return choice;
    }

    /// <summary>D-25: the base (Phase 8 chain) choice of the action that produced <paramref name="animation"/>; idle otherwise.</summary>
    public AnimationChoice BaseFor(LoadedPack pack, string animation) =>
        AnimationChains.For(pack, _animAction.TryGetValue(animation, out var action) ? action : "idle");

    public TimeSpan? UntilEmotionExpiry(TimeSpan now) => Enabled ? _model.UntilNextExpiry(now) : null;
}

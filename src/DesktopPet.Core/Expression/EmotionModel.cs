namespace DesktopPet.Core.Expression;

/// <summary>
/// Pure per-pet emotion state machine (LIFE-01). No clock, randomness, environment or OS type: time is the
/// <c>now</c> argument. An ordinary instance, so each pet owns one (D-26). Not persisted (D-13).
/// Priority: Scared > Grumpy(annoyed) > Excited > Curious > Sleepy > Sad > Grumpy(hunger) > Lonely > Happy > Neutral.
/// </summary>
public sealed class EmotionModel
{
    private static readonly TimeSpan NoTime = TimeSpan.MinValue;

    // Mood state: active flag plus the time it was entered (for the dwell).
    private bool _sleepy, _sad, _grumpyHunger;
    private TimeSpan _sleepySince, _sadSince, _grumpyHungerSince;

    // Timed state: last trigger time, NoTime when idle.
    private TimeSpan _scared = NoTime, _annoyed = NoTime, _excited = NoTime, _curious = NoTime, _lonely = NoTime, _happy = NoTime;

    // Phase 10 (D-19): short timed Sleepy/Sad overlay for night greeting / low battery reactions.
    private TimeSpan _reactionSleepy = NoTime, _reactionSad = NoTime;

    /// <summary>How long a reaction mood overlay lasts.</summary>
    public static readonly TimeSpan ReactionMoodTtl = TimeSpan.FromSeconds(8);

    // Phase 14: caller-timed Happy/Excited/Curious/Sleepy overlays (greeting, pounce, invite, drowsy).
    private TimeSpan _ovHappy = NoTime, _ovExcited = NoTime, _ovCurious = NoTime, _ovSleepy = NoTime;
    private TimeSpan _ovHappyTtl, _ovExcitedTtl, _ovCuriousTtl, _ovSleepyTtl;

    public Emotion Current { get; private set; } = Emotion.Neutral;

    /// <summary>Starts a timed Happy, Excited, Curious or Sleepy overlay at the normal priority slot; ttl clamped to 1 ms..60 s; other moods are ignored.</summary>
    public void NoteTimedMood(Emotion mood, TimeSpan now, TimeSpan ttl)
    {
        var min = TimeSpan.FromMilliseconds(1);
        if (ttl < min) ttl = min;
        else if (ttl > ExpressionTuning.MaxTimedMoodTtl) ttl = ExpressionTuning.MaxTimedMoodTtl;
        switch (mood)
        {
            case Emotion.Happy: _ovHappy = now; _ovHappyTtl = ttl; break;
            case Emotion.Excited: _ovExcited = now; _ovExcitedTtl = ttl; break;
            case Emotion.Curious: _ovCurious = now; _ovCuriousTtl = ttl; break;
            case Emotion.Sleepy: _ovSleepy = now; _ovSleepyTtl = ttl; break;
        }
    }

    public void ClearTimedMood(Emotion mood)
    {
        switch (mood)
        {
            case Emotion.Happy: _ovHappy = NoTime; break;
            case Emotion.Excited: _ovExcited = NoTime; break;
            case Emotion.Curious: _ovCurious = NoTime; break;
            case Emotion.Sleepy: _ovSleepy = NoTime; break;
        }
    }

    /// <summary>Starts a short Sleepy or Sad overlay at the normal Sleepy/Sad priority; other moods are ignored.</summary>
    public void NoteReactionMood(Emotion mood, TimeSpan now)
    {
        if (mood == Emotion.Sleepy) _reactionSleepy = now;
        else if (mood == Emotion.Sad) _reactionSad = now;
    }

    public void Step(EmotionInputs inputs, TimeSpan now)
    {
        var needs = inputs.Needs.Clamped();
        ExpireTimed(now);
        StepMoods(needs, now);
        StepTransients(inputs, now);
        StepLonely(inputs, needs, now);
        if (inputs.PettedRecently || inputs.EatCompleted) _happy = now;
        Current = Resolve();
    }

    /// <summary>Time to the nearest transient, Lonely or Happy expiry; null when nothing can expire. Never negative.</summary>
    public TimeSpan? UntilNextExpiry(TimeSpan now)
    {
        TimeSpan? best = null;
        void Consider(TimeSpan start, TimeSpan ttl)
        {
            if (start == NoTime) return;
            var left = start + ttl - now;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            if (best is null || left < best) best = left;
        }
        Consider(_scared, ExpressionTuning.ScaredTtl);
        Consider(_annoyed, ExpressionTuning.GrumpyAnnoyedTtl);
        Consider(_excited, ExpressionTuning.ExcitedTtl);
        Consider(_curious, ExpressionTuning.CuriousTtl);
        Consider(_lonely, ExpressionTuning.LonelyTtl);
        Consider(_happy, ExpressionTuning.HappyDecay);
        Consider(_reactionSleepy, ReactionMoodTtl);
        Consider(_reactionSad, ReactionMoodTtl);
        Consider(_ovHappy, _ovHappyTtl);
        Consider(_ovExcited, _ovExcitedTtl);
        Consider(_ovCurious, _ovCuriousTtl);
        Consider(_ovSleepy, _ovSleepyTtl);
        return best;
    }

    private void ExpireTimed(TimeSpan now)
    {
        Expire(ref _scared, ExpressionTuning.ScaredTtl, now);
        Expire(ref _annoyed, ExpressionTuning.GrumpyAnnoyedTtl, now);
        Expire(ref _excited, ExpressionTuning.ExcitedTtl, now);
        Expire(ref _curious, ExpressionTuning.CuriousTtl, now);
        Expire(ref _lonely, ExpressionTuning.LonelyTtl, now);
        Expire(ref _happy, ExpressionTuning.HappyDecay, now);
        Expire(ref _reactionSleepy, ReactionMoodTtl, now);
        Expire(ref _reactionSad, ReactionMoodTtl, now);
        Expire(ref _ovHappy, _ovHappyTtl, now);
        Expire(ref _ovExcited, _ovExcitedTtl, now);
        Expire(ref _ovCurious, _ovCuriousTtl, now);
        Expire(ref _ovSleepy, _ovSleepyTtl, now);
    }

    private static void Expire(ref TimeSpan start, TimeSpan ttl, TimeSpan now)
    {
        if (start != NoTime && now - start >= ttl) start = NoTime;
    }

    private void StepMoods(Needs n, TimeSpan now)
    {
        Schmitt(ref _sleepy, ref _sleepySince, n.Energy < ExpressionTuning.SleepyEnterEnergy,
            n.Energy >= ExpressionTuning.SleepyExitEnergy, now);
        Schmitt(ref _sad, ref _sadSince, n.Happiness < ExpressionTuning.SadEnterHappiness,
            n.Happiness >= ExpressionTuning.SadExitHappiness, now);
        Schmitt(ref _grumpyHunger, ref _grumpyHungerSince, n.Hunger < ExpressionTuning.GrumpyHungerEnter,
            n.Hunger >= ExpressionTuning.GrumpyHungerExit, now);
    }

    private static void Schmitt(ref bool active, ref TimeSpan since, bool enter, bool exit, TimeSpan now)
    {
        if (!active)
        {
            if (enter) { active = true; since = now; }
        }
        else if (exit && now - since >= ExpressionTuning.MoodMinDwell)
        {
            active = false;
        }
    }

    // A re-trigger refreshes the start; priority in Resolve decides which live one shows.
    private void StepTransients(EmotionInputs i, TimeSpan now)
    {
        if ((i.Held && i.HeldFor >= ExpressionTuning.ScaredHeld) || i.LandingImpactArt >= ExpressionTuning.ImpactHardArtPxPerS)
            _scared = now;
        if (i.AnnoyedNow) _annoyed = now;
        if (i.ThrownLanded || i.PlayArrived || i.EatCompleted) _excited = now;
        if (i.CursorNear && i.CursorNearFor >= ExpressionTuning.CuriousNearFor) _curious = now;
    }

    // D-09: starts only on the AwayLong edge step (return from a long away), never while away.
    private void StepLonely(EmotionInputs i, Needs n, TimeSpan now)
    {
        if (i.IsAway) { _lonely = NoTime; return; }
        if (i.AwayLong && n.Happiness < ExpressionTuning.LonelyHappinessBelow) _lonely = now;
    }

    private Emotion Resolve()
    {
        if (_scared != NoTime) return Emotion.Scared;
        if (_annoyed != NoTime) return Emotion.Grumpy;
        if (_excited != NoTime || _ovExcited != NoTime) return Emotion.Excited;
        if (_curious != NoTime || _ovCurious != NoTime) return Emotion.Curious;
        if (_sleepy || _reactionSleepy != NoTime || _ovSleepy != NoTime) return Emotion.Sleepy;
        if (_sad || _reactionSad != NoTime) return Emotion.Sad;
        if (_grumpyHunger) return Emotion.Grumpy;
        if (_lonely != NoTime) return Emotion.Lonely;
        if (_happy != NoTime || _ovHappy != NoTime) return Emotion.Happy;
        return Emotion.Neutral;
    }
}

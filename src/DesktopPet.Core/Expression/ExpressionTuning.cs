namespace DesktopPet.Core.Expression;

/// <summary>Every emotion threshold and duration (D-02, 09-RESEARCH 1.2). Tuned only by the noise test (D-02).</summary>
public static class ExpressionTuning
{
    // Mood enter/exit (Schmitt trigger) thresholds.
    public const double SleepyEnterEnergy = 35;
    public const double SleepyExitEnergy = 45;
    public const double SadEnterHappiness = 30;
    public const double SadExitHappiness = 40;
    public const double GrumpyHungerEnter = 25;
    public const double GrumpyHungerExit = 35;

    /// <summary>Minimum time a mood emotion stays active once entered.</summary>
    public static readonly TimeSpan MoodMinDwell = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan HappyDecay = TimeSpan.FromMinutes(3);

    // Transient lifetimes, counted from the last trigger.
    public static readonly TimeSpan ScaredTtl = TimeSpan.FromSeconds(4);
    public static readonly TimeSpan GrumpyAnnoyedTtl = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan ExcitedTtl = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan CuriousTtl = TimeSpan.FromSeconds(6);
    public static readonly TimeSpan LonelyTtl = TimeSpan.FromSeconds(90);

    /// <summary>Held at least this long makes the pet Scared (struggle onset).</summary>
    public static readonly TimeSpan ScaredHeld = TimeSpan.FromSeconds(1.5);

    /// <summary>D-12: landing impact in art px/s at or above which the pet is Scared. Single tunable constant.</summary>
    public const double ImpactHardArtPxPerS = 900.0;

    /// <summary>Cursor must stay near this long (within 2 widths) to make the pet Curious.</summary>
    public static readonly TimeSpan CuriousNearFor = TimeSpan.FromSeconds(1);
    public const double CuriousNearWidths = 2;

    /// <summary>D-09: away of at least this long, then Lonely on return while Happiness is below the limit.</summary>
    public static readonly TimeSpan LonelyAwayMin = TimeSpan.FromMinutes(10);
    public const double LonelyHappinessBelow = 70;

    // Phase 14 timed mood overlays.
    public static readonly TimeSpan GreetHappyFor = TimeSpan.FromSeconds(4);
    public static readonly TimeSpan GreetExcitedFor = TimeSpan.FromSeconds(6);
    public static readonly TimeSpan PounceExcitedFor = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan InviteCuriousFor = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan DrowsyRefreshFor = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan MaxTimedMoodTtl = TimeSpan.FromSeconds(60);
}

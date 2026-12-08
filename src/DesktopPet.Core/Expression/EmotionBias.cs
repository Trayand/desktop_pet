namespace DesktopPet.Core.Expression;

/// <summary>D-24 / D-02: multiply-only emotion bias on behaviour weights (09-RESEARCH 1.4). Composed BEFORE the activity
/// profile: <c>ActivityProfile.Apply(EmotionBias.Apply(raw, emotion))</c>. Zeros stay zero, EatWeight and GoHomeWeight
/// are never touched, and NeedsBias gets no new field. Pure: no clock, Random or Win32.</summary>
public static class EmotionBias
{
    /// <summary>Longer idle note for Sad; the controller multiplies it with ActivityProfile.IdleDurationScale.</summary>
    public const double SadIdleScale = 1.5;

    private readonly record struct Multipliers(
        double Walk = 1, double Run = 1, double Jump = 1, double Chase = 1, double Look = 1, double Sit = 1, double Sleep = 1);

    private static Multipliers For(Emotion emotion) => emotion switch
    {
        Emotion.Happy => new(Jump: 1.2, Chase: 1.2),
        Emotion.Sad => new(Walk: 0.6, Run: 0.3, Jump: 0.5, Chase: 0.5, Look: 0.5, Sit: 1.5),
        Emotion.Sleepy => new(Walk: 0.7, Run: 0.5, Jump: 0.5, Look: 0.7, Sit: 1.2, Sleep: 2.0),
        Emotion.Excited => new(Walk: 1.2, Run: 2.0, Jump: 1.5, Chase: 1.3, Sit: 0.6, Sleep: 0.5),
        Emotion.Grumpy => new(Walk: 0.8, Run: 0.8, Jump: 0.8, Chase: 0.0, Look: 0.5),
        Emotion.Scared => new(Walk: 0.5, Run: 0.0, Jump: 0.0, Chase: 0.0, Look: 0.5),
        Emotion.Curious => new(Chase: 1.5, Look: 2.5, Sleep: 0.8),
        Emotion.Lonely => new(Jump: 0.8, Chase: 2.0, Sit: 1.5, Sleep: 0.5),
        _ => new(1, 1, 1, 1, 1, 1, 1),
    };

    public static NeedsBias Apply(NeedsBias bias, Emotion emotion)
    {
        var m = For(emotion);
        return bias with
        {
            WalkMultiplier = bias.WalkMultiplier * m.Walk,
            RunMultiplier = bias.RunMultiplier * m.Run,
            JumpMultiplier = bias.JumpMultiplier * m.Jump,
            ChaseMultiplier = bias.ChaseMultiplier * m.Chase,
            LookMultiplier = bias.LookMultiplier * m.Look,
            SitMultiplier = bias.SitMultiplier * m.Sit,
            SleepMultiplier = bias.SleepMultiplier * m.Sleep,
        };
    }

    public static double IdleScale(Emotion emotion) => emotion == Emotion.Sad ? SadIdleScale : 1.0;
}

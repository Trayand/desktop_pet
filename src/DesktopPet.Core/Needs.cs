namespace DesktopPet.Core;

/// <summary>Pet needs, each 0..100 (100 is best). Never punishing: there is no dead state (D-04).</summary>
public readonly record struct Needs(double Hunger, double Energy, double Happiness)
{
    public static Needs Initial { get; } = new(70, 70, 70);

    public Needs Clamped() => new(Clamp(Hunger), Clamp(Energy), Clamp(Happiness));

    internal static double Clamp(double v) => double.IsNaN(v) ? 0 : Math.Clamp(v, 0, 100);
}

/// <summary>Change per hour for each need.</summary>
public readonly record struct NeedRate(double Hunger, double Energy, double Happiness);

public sealed record NeedsRates(NeedRate Awake, NeedRate Napping, NeedRate Closed)
{
    // D-01 awake / napping; D-04 closed = half rate with energy +15. Owner feedback: awake hunger -30/h, so a fed cat
    // (70) is hungry (40) after about an hour; the napping and offline rates are unchanged.
    public static NeedsRates Default { get; } = new(
        new NeedRate(-30, -8, -6),
        new NeedRate(-6, 6, 0),
        new NeedRate(-6, 15, -3));
}

public enum NeedsMode { Awake, Napping, Offline }

public static class NeedsThresholds
{
    public const double Hungry = 40;
    public const double Tired = 35;
    public const double VeryTired = 25;
    public const double Sad = 30;
    public const double EatBelow = 85;
    public const double SleepWake = 90;
    public const double OfflineFloor = 25;
}

public static class NeedsMath
{
    public const double MaxStepSeconds = 60;
    public const double MaxOfflineHours = 8;

    public static Needs Integrate(Needs n, TimeSpan elapsed, NeedsMode mode, NeedsRates rates)
    {
        var secs = elapsed.TotalSeconds;
        if (double.IsNaN(secs) || double.IsInfinity(secs) || secs <= 0) return n.Clamped();
        secs = Math.Min(secs, MaxStepSeconds);
        var hours = secs / 3600.0;
        return mode switch
        {
            NeedsMode.Awake => Apply(n, rates.Awake, hours, floors: false),
            NeedsMode.Napping => Apply(n, rates.Napping, hours, floors: false),
            _ => Apply(n, rates.Closed, hours, floors: true),
        };
    }

    public static Needs OfflineDecay(Needs n, TimeSpan closed, NeedsRates rates)
    {
        var h = closed.TotalHours;
        if (double.IsNaN(h) || h <= 0) return n;
        h = Math.Min(h, MaxOfflineHours);
        return Apply(n, rates.Closed, h, floors: true);
    }

    private static Needs Apply(Needs n, NeedRate r, double hours, bool floors)
    {
        var hunger = n.Hunger + r.Hunger * hours;
        var happiness = n.Happiness + r.Happiness * hours;
        if (floors)
        {
            // A floor never raises a value that is already below it.
            hunger = Math.Max(hunger, Math.Min(n.Hunger, NeedsThresholds.OfflineFloor));
            happiness = Math.Max(happiness, Math.Min(n.Happiness, NeedsThresholds.OfflineFloor));
        }
        return new Needs(hunger, n.Energy + r.Energy * hours, happiness).Clamped();
    }
}

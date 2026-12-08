namespace DesktopPet.Core;

/// <summary>Where a need-driven target is, relative to the pet. Distance in art px. ViaReach means the pet must first
/// hop to the surface that holds the target, reusing the Reach behaviour.</summary>
public readonly record struct ApproachHint(bool Available, int Direction, double DistanceArt, bool ViaReach = false, bool ViaWall = false);

/// <summary>D-17: every need-driven selection weight in one tunable record. Thresholds come from NeedsThresholds (D-02).</summary>
public sealed record NeedsBias(
    double EatWeight, double GoHomeWeight, double SleepMultiplier, double SitMultiplier, double WalkMultiplier,
    double RunMultiplier, double JumpMultiplier, double ChaseMultiplier, double LookMultiplier)
{
    public const double EatWeightBase = 25, EatWeightHungry = 40, GoHomeWeightValue = 100;
    public const double TiredSleepMultiplier = 4, SadMultiplier = 2, QuietSitMultiplier = 1.5;
    public const double NapWalkMultiplier = 0.5, NapRestMultiplier = 2;

    public static NeedsBias Neutral { get; } = new(0, 0, 1, 1, 1, 1, 1, 1, 1);

    public static NeedsBias From(Needs needs, bool napping, bool foodAvailable, bool homeReachable)
    {
        var eat = 0.0;
        if (foodAvailable && needs.Hunger < NeedsThresholds.EatBelow)
            eat = needs.Hunger < NeedsThresholds.Hungry ? EatWeightHungry : EatWeightBase;

        var goHome = homeReachable && needs.Energy < NeedsThresholds.VeryTired ? GoHomeWeightValue : 0.0;
        var sleep = needs.Energy < NeedsThresholds.Tired ? TiredSleepMultiplier : 1.0;
        var sit = !foodAvailable && needs.Hunger < NeedsThresholds.Hungry ? QuietSitMultiplier : 1.0;
        var sad = needs.Happiness < NeedsThresholds.Sad ? SadMultiplier : 1.0;
        double walk = 1, run = 1, jump = 1, chase = sad, look = sad;

        if (napping)
        {
            walk = NapWalkMultiplier;
            run = 0; jump = 0; chase = 0;
            sit *= NapRestMultiplier;
            sleep *= NapRestMultiplier;
        }
        return new NeedsBias(eat, goHome, sleep, sit, walk, run, jump, chase, look);
    }
}

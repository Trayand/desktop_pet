namespace DesktopPet.Core;

/// <summary>Single tuning record for the physics world. All distances and speeds are in art px (D-09);
/// the simulation multiplies them by the current scale each step.</summary>
public sealed record PhysicsTuning
{
    public double GravityArt { get; init; } = 1800;
    public double TerminalVyArt { get; init; } = 1500;
    public double FloorRestitution { get; init; } = 0.45;
    public double WallRestitution { get; init; } = 0.6;
    public double FrictionK { get; init; } = 6;
    public double FrictionStopArt { get; init; } = 20;
    public double JumpImpulseArt { get; init; } = 540;
    public double JumpVxArt { get; init; } = 150;
    public double LandingCancelArt { get; init; } = 120;
    public double StepUpMaxArt { get; init; } = 12;
    public double FloorTolArt { get; init; } = 2;
    public double WallGrabMinSpeedArt { get; init; } = 300;
    public double ClimbCapFraction { get; init; } = 0.7;
    public double SubStepSeconds { get; init; } = 1.0 / 120.0;
    public double MaxDtSeconds { get; init; } = 0.05;
    public int MaxBounces { get; init; } = 4;
    public int MaxSubsteps { get; init; } = 6;

    /// <summary>Whole-desktop mode only: exponential slide friction (per second) of a thrown pet, and the share of speed kept
    /// when it bounces off a work-area edge. Unused by the platformer.</summary>
    public double FreeSlideFrictionK { get; init; } = 3;
    public double FreeBounceRestitution { get; init; } = 0.5;

    public static PhysicsTuning Default => new();
}

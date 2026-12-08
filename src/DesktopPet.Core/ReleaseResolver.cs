namespace DesktopPet.Core;

public enum ReleaseKind { Fall, Recover }

/// <summary>For Recover, TargetCx/TargetFeetY is the valid placement; for Fall they equal the release position.</summary>
public readonly record struct ReleaseDecision(ReleaseKind Kind, double VxArt, double VyArt, bool Thrown, double TargetCx, double TargetFeetY);

/// <summary>D-20/D-25/D-26: pure release decision (drop, throw, or recover-glide) so the controller holds no release logic.</summary>
public static class ReleaseResolver
{
    public static ReleaseDecision Resolve(WorldGeometry world, double cx, double feetY, int bodyW, int size, ThrowResult est)
    {
        if (!world.CoversBody(cx, feetY, bodyW, size))
        {
            var (nx, ny) = world.NearestValidPlacement(cx, feetY, bodyW, size);
            return new ReleaseDecision(ReleaseKind.Recover, 0, 0, false, nx, ny);
        }

        var finite = double.IsFinite(est.VxArt) && double.IsFinite(est.VyArt);
        if (est.IsThrow && finite)
            return new ReleaseDecision(ReleaseKind.Fall, est.VxArt, est.VyArt, true, cx, feetY);
        return new ReleaseDecision(ReleaseKind.Fall, 0, 0, false, cx, feetY);
    }
}

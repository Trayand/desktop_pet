namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The fox's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Fox(Renderer r, bool greet)
    {
        if (!greet)
        {
            // "Yip!": one short, sharp bark that jumps up and drops.
            Yip(r, 0.02, 0.14, 900);
            return;
        }

        // "Yip-yip-yiii!"
        Yip(r, 0, 0.11, 850);
        Yip(r, 0.15, 0.11, 950);
        Yip(r, 0.31, 0.2, 1000);
    }

    private static void Yip(Renderer r, double start, double len, double f0) =>
        r.Note(start, len, u => u < 0.3 ? f0 + 600 * (u / 0.3) : f0 + 600 - 550 * ((u - 0.3) / 0.7),
            (p, _) => Math.Sin(p) + 0.35 * Math.Sin(2 * p) + 0.15 * Math.Sin(3 * p), 0.008, 0.04);
}

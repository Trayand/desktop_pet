namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The owl's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Owl(Renderer r, bool greet)
    {
        if (!greet)
        {
            // "Hoo-hoo".
            Hoot(r, 0, 0.12, 430);
            Hoot(r, 0.16, 0.16, 400);
            return;
        }

        // "Hoo, hu-hooo!": a short one, a quick grace note and a long one.
        Hoot(r, 0, 0.13, 420);
        Hoot(r, 0.18, 0.07, 470);
        Hoot(r, 0.27, 0.27, 440);
    }

    /// <summary>One round, breathy hoot: a soft tone that swells and sags slightly, over a little air.</summary>
    private static void Hoot(Renderer r, double start, double len, double f0)
    {
        r.Note(start, len, u => f0 * (0.94 + 0.08 * Math.Sin(Math.PI * u)),
            (p, _) => Math.Sin(p) + 0.18 * Math.Sin(2 * p) + 0.05 * Math.Sin(3 * p), 0.028, 0.045);
        r.Noise(start, len, 0.07, 0.03, 0.04, smooth: 0.09);
    }
}

namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The red panda's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void RedPanda(Renderer r, bool greet)
    {
        if (!greet)
        {
            // A soft, airy "squee".
            Squee(r, 0.02, 0.22, 1500);
            return;
        }

        // "Squee-ee": a little one and a longer, higher one.
        Squee(r, 0, 0.16, 1450);
        Squee(r, 0.22, 0.29, 1700);
    }

    private static void Squee(Renderer r, double start, double len, double f0)
    {
        r.Note(start, len, u => f0 + 320 * Math.Sin(Math.PI * u) + 45 * Math.Sin(TwoPi * 7 * u),
            (p, _) => Math.Sin(p) + 0.08 * Math.Sin(2 * p), 0.04, 0.08);
        r.Noise(start, len, 0.05, 0.04, 0.06, smooth: 0.3);
    }
}

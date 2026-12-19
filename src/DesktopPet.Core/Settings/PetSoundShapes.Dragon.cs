namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The baby dragon's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Dragon(Renderer r, bool greet)
    {
        if (!greet)
        {
            // A tiny "grrr".
            Growl(r, 0, 0.3, 210);
            return;
        }

        // "Grr-rrao!": a growl, then a small squeaky roar.
        Growl(r, 0, 0.2, 200);
        r.Note(0.24, 0.28, u => 420 + 320 * Math.Sin(Math.PI * u), SoftSquare, 0.02, 0.08, level: 0.7);
    }

    private static void Growl(Renderer r, double start, double len, double f0)
    {
        r.Note(start, len, u => f0 * (0.9 + 0.25 * u),
            (p, u) => (Math.Sin(p) + 0.5 * Math.Sin(2 * p) + 0.3 * Math.Sin(3 * p)) * (0.55 + 0.45 * Math.Sin(TwoPi * 34 * len * u)),
            0.02, 0.06);
        r.Noise(start, len, 0.15, 0.02, 0.06, smooth: 0.15);
    }
}

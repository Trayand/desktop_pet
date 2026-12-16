namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The penguin's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Penguin(Renderer r, bool greet)
    {
        if (!greet)
        {
            // "Pip-mraa": a tiny peep, then a short nasal bray.
            r.Note(0, 0.07, u => 1350 + 500 * u, Math.Sin, 0.012, 0.025, level: 0.55);
            r.Note(0.09, 0.23, BrayPitch(540), Bray, 0.02, 0.06);
            return;
        }

        // "Mraa-mraaa, pip!": two brays, the second higher, and a happy peep.
        r.Note(0, 0.16, BrayPitch(500), Bray, 0.02, 0.04);
        r.Note(0.19, 0.23, BrayPitch(600), Bray, 0.02, 0.05);
        r.Note(0.44, 0.09, u => 1450 + 650 * u, Math.Sin, 0.012, 0.03, level: 0.6);
    }

    // Reedy and nasal (strong upper harmonics), fluttering like a little donkey.
    private static double Bray(double p, double u) =>
        (0.35 * Math.Sin(p) + 0.6 * Math.Sin(2 * p) + 0.45 * Math.Sin(3 * p) + 0.2 * Math.Sin(5 * p))
        * (0.7 + 0.3 * Math.Sin(TwoPi * 6 * u));

    private static Func<double, double> BrayPitch(double f0) => u =>
        (u < 0.25 ? f0 - 60 + 240 * u : f0 - 80 * (u - 0.25)) * (1 + 0.025 * Math.Sin(TwoPi * 7 * u));
}

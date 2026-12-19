namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The capybara's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Capybara(Renderer r, bool greet)
    {
        if (!greet)
        {
            // A calm, closed-mouth "mmmm".
            Hum(r, 0, 0.31, 240);
            return;
        }

        // "Mm-hmmm": the second note a little higher.
        Hum(r, 0, 0.18, 220);
        Hum(r, 0.23, 0.3, 270);
    }

    private static void Hum(Renderer r, double start, double len, double f0) =>
        r.Note(start, len, u => f0 * (1 + 0.04 * Math.Sin(Math.PI * u) + 0.008 * Math.Sin(TwoPi * 5 * u)),
            (p, _) => Math.Sin(p) + 0.2 * Math.Sin(2 * p) + 0.08 * Math.Sin(3 * p), 0.06, 0.09);
}

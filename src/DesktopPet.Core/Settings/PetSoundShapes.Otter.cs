namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The otter's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Otter(Renderer r, bool greet)
    {
        if (!greet)
        {
            // "Chirp-chirp!"
            Peep(r, 0.01, 0.1, 1500);
            Peep(r, 0.16, 0.12, 1700);
            return;
        }

        // "Chirp-chirp-chirrup!"
        Peep(r, 0, 0.09, 1450);
        Peep(r, 0.12, 0.09, 1600);
        Peep(r, 0.26, 0.24, 1800);
    }

    private static void Peep(Renderer r, double start, double len, double f0) =>
        r.Note(start, len, u => f0 + 750 * Math.Sin(Math.PI * u), (p, _) => Math.Sin(p) + 0.2 * Math.Sin(2 * p), 0.01, 0.03);
}

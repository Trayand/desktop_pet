namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The sheep's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Sheep(Renderer r, bool greet)
    {
        if (!greet)
        {
            // "Baa": one bleat with a wobbling voice.
            Bleat(r, 0, 0.31, 390);
            return;
        }

        // "Ba-baaa!"
        Bleat(r, 0, 0.15, 420);
        Bleat(r, 0.2, 0.33, 370);
    }

    private static void Bleat(Renderer r, double start, double len, double f0) =>
        r.Note(start, len, u => f0 * (1.05 - 0.12 * u),
            (p, u) => (Math.Sin(p) + 0.45 * Math.Sin(2 * p) + 0.3 * Math.Sin(3 * p)) * (0.65 + 0.35 * Math.Sin(TwoPi * 26 * len * u)),
            0.025, 0.07);
}

namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The axolotl's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Axolotl(Renderer r, bool greet)
    {
        if (!greet)
        {
            // "Bloop": a bubble rising.
            Bloop(r, 0.02, 0.2, 380);
            return;
        }

        // "Blip-bloop!"
        Bloop(r, 0, 0.14, 460);
        Bloop(r, 0.2, 0.3, 340);
    }

    private static void Bloop(Renderer r, double start, double len, double f0) =>
        r.Note(start, len, u => f0 * (1 + 1.4 * u * u), Math.Sin, 0.015, 0.04);
}

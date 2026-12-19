namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The snake's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Snake(Renderer r, bool greet)
    {
        if (!greet)
        {
            // A soft "sss".
            Hiss(r, 0, 0.31);
            return;
        }

        // "Sss-ssss!"
        Hiss(r, 0, 0.17);
        Hiss(r, 0.22, 0.31);
    }

    private static void Hiss(Renderer r, double start, double len) => r.Noise(start, len, 0.8, 0.07, 0.1, smooth: 0.8);
}

namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The hedgehog's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Hedgehog(Renderer r, bool greet)
    {
        if (!greet)
        {
            // "Snff-snff": two little sniffs through the nose.
            Sniff(r, 0.01, 0.1);
            Sniff(r, 0.17, 0.12);
            return;
        }

        // "Snff-snff-snuffle!"
        Sniff(r, 0, 0.09);
        Sniff(r, 0.13, 0.09);
        Sniff(r, 0.28, 0.23);
    }

    private static void Sniff(Renderer r, double start, double len)
    {
        r.Noise(start, len, 0.8, 0.02, 0.04, smooth: 0.35);
        r.Note(start, len, u => 520 + 200 * u, Math.Sin, 0.02, 0.04, level: 0.15);
    }
}

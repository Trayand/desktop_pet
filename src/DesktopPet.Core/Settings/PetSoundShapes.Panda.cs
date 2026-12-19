namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The panda's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Panda(Renderer r, bool greet)
    {
        if (!greet)
        {
            // A low, round "hrrmf".
            Grunt(r, 0.01, 0.28, 170);
            return;
        }

        // "Hm-hrrmm".
        Grunt(r, 0, 0.17, 190);
        Grunt(r, 0.22, 0.3, 160);
    }

    private static void Grunt(Renderer r, double start, double len, double f0)
    {
        r.Note(start, len, u => f0 * (1.1 - 0.35 * u),
            (p, u) => (Math.Sin(p) + 0.5 * Math.Sin(2 * p) + 0.25 * Math.Sin(3 * p)) * (0.75 + 0.25 * Math.Sin(TwoPi * 8 * u)),
            0.025, 0.07);
        r.Noise(start, len, 0.12, 0.02, 0.06, smooth: 0.06);
    }
}

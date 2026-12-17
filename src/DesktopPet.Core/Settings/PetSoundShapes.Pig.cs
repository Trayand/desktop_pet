namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The pig's voice: <paramref name="greet"/> is "oink-oink-weee!", else a short two-part oink.</summary>
    private static void Pig(Renderer r, bool greet)
    {
        if (!greet)
        {
            Oink(r, 0, 0.12, 260);
            Oink(r, 0.15, 0.15, 230);
            return;
        }
        Oink(r, 0, 0.11, 250);
        Oink(r, 0.14, 0.11, 280);
        // the happy squeal: shoots up, wobbles and tips over at the end
        r.Note(0.29, 0.24,
            u => (u < 0.55 ? 700 + 900 * (u / 0.55) : 1600 - 500 * ((u - 0.55) / 0.45)) + 70 * Math.Sin(TwoPi * 7 * u),
            (p, _) => Math.Sin(p) + 0.35 * Math.Sin(2 * p) + 0.15 * Math.Sin(3 * p), 0.02, 0.06, level: 0.5);
    }

    /// <summary>One "oink": a low nasal grunt that bends up then down, fluttered by the snout, with a snort of noise.</summary>
    private static void Oink(Renderer r, double start, double len, double f0)
    {
        r.Note(start, len, u => f0 * (1 + 0.45 * Math.Sin(Math.PI * Math.Min(1, u * 1.4)) - 0.2 * u),
            (p, u) => Math.Tanh(2.5 * (Math.Sin(p) + 0.7 * Math.Sin(3 * p) + 0.5 * Math.Sin(4 * p)))
                * (0.65 + 0.35 * Math.Sin(TwoPi * 45 * len * u)),
            0.012, 0.035);
        r.Noise(start, 0.04, 0.3, 0.006, 0.025, smooth: 0.2);
    }
}

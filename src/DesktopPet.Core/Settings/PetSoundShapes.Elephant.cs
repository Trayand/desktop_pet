namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The elephant's voice: <paramref name="greet"/> is "pa-PAWOOO!", else one short trumpet.</summary>
    private static void Elephant(Renderer r, bool greet)
    {
        if (!greet)
        {
            Trumpet(r, 0, 0.3, 430, 680);
            return;
        }
        Trumpet(r, 0, 0.13, 400, 520);
        Trumpet(r, 0.17, 0.36, 470, 790);
    }

    /// <summary>A small brassy toot: a quick scoop up to the note, a growing flutter, a little fall, and some breath.</summary>
    private static void Trumpet(Renderer r, double start, double len, double low, double high)
    {
        r.Note(start, len,
            u =>
            {
                double f = u < 0.25 ? low + (high - low) * Math.Sin(Math.PI / 2 * (u / 0.25)) : high - 0.3 * (high - low) * ((u - 0.25) / 0.75);
                return f * (1 + 0.035 * u * Math.Sin(TwoPi * 22 * len * u));
            },
            (p, u) => Math.Tanh(1.8 * (Math.Sin(p) + 0.6 * Math.Sin(2 * p) + 0.45 * Math.Sin(3 * p) + 0.25 * Math.Sin(4 * p)))
                * (0.8 + 0.2 * Math.Sin(TwoPi * 30 * len * u)),
            0.025, 0.07);
        r.Noise(start, len, 0.12, 0.02, 0.07, smooth: 0.35);
    }
}

namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The monkey's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Monkey(Renderer r, bool greet)
    {
        if (!greet)
        {
            // "Ook-ik-ik": a quick chatter.
            for (int k = 0; k < 4; k++) Ook(r, 0.075 * k, 0.055, k % 2 == 0 ? 620 : 820);
            return;
        }

        // "Ook-ook... eee-ik-ik-ik!"
        Ook(r, 0, 0.09, 520);
        Ook(r, 0.11, 0.09, 600);
        for (int k = 0; k < 4; k++) Ook(r, 0.25 + 0.07 * k, 0.055, 760 + 90 * k);
    }

    private static void Ook(Renderer r, double start, double len, double f0) =>
        r.Note(start, len, u => f0 + 380 * Math.Sin(Math.PI * u), SoftSquare, 0.008, 0.02, level: 0.8);
}

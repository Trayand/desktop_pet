namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The turtle's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Turtle(Renderer r, bool greet)
    {
        // A soft, round little "mrip": a low sine that slides up slowly, with a gentle start and a long tail.
        r.Note(0, 0.24, u => 390 + 210 * u * u + 8 * Math.Sin(TwoPi * 3 * u), TurtleTone, 0.05, 0.09);
        if (greet) r.Note(0.29, 0.24, u => 470 + 270 * u * u + 8 * Math.Sin(TwoPi * 3 * u), TurtleTone, 0.05, 0.1);
    }

    private static double TurtleTone(double p, double u) => Math.Sin(p) + 0.18 * Math.Sin(2 * p);
}

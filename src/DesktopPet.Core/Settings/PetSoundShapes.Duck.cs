namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The duck's voice: <paramref name="greet"/> is the two-part welcome, else the short call.</summary>
    private static void Duck(Renderer r, bool greet)
    {
        if (greet)
        {
            // "Quack-quack-quack!": three quick ones, stepping down, the last a little longer.
            Quack(r, 0, 0.12, 620);
            Quack(r, 0.15, 0.12, 580);
            Quack(r, 0.3, 0.2, 540);
        }
        else
        {
            // "Quack, quack."
            Quack(r, 0, 0.13, 600);
            Quack(r, 0.16, 0.15, 540);
        }
    }

    // Short, raspy and falling: the pitch drops fast and the "wa" opens up in the middle.
    private static void Quack(Renderer r, double start, double len, double f0)
    {
        r.Note(start, len, u => f0 * (1 - 0.34 * Math.Sqrt(u)), (p, u) =>
        {
            double open = Math.Sin(Math.PI * Math.Min(1, u * 1.4));
            double rasp = 0.72 + 0.28 * Math.Sin(TwoPi * 9 * u);
            return rasp * (0.45 * Math.Sin(p) + open * (0.5 * Math.Sin(2 * p) + 0.55 * Math.Sin(3 * p) + 0.3 * Math.Sin(4 * p)));
        }, 0.008, 0.035);
        r.Noise(start, 0.03, 0.18, 0.004, 0.02, smooth: 0.35);
    }
}

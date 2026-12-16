namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>
    /// The rabbit's voice: a tiny soft squeak followed by a little foot thump; the greeting is a short low purr, then two
    /// happy squeaks and the thump.
    /// </summary>
    private static void Rabbit(Renderer r, bool greet)
    {
        static double Soft(double p, double u) => Math.Sin(p) + 0.12 * Math.Sin(2 * p);

        void Squeak(double at, double f0, double level) =>
            r.Note(at, 0.085, u => f0 + 420 * Math.Sin(Math.PI * u), Soft, 0.015, 0.035, level: level);

        void Thump(double at)
        {
            r.Note(at, 0.09, u => 165 * Math.Pow(0.5, u), Math.Sin, 0.006, 0.03, level: 0.9, decay: 0.035);
            r.Noise(at, 0.03, 0.2, 0.004, 0.02, smooth: 0.06);
        }

        if (!greet)
        {
            Squeak(0, 1350, 0.6);
            Squeak(0.1, 1550, 0.5);
            Thump(0.22);
            return;
        }

        // Purr: a low hum pulsed about 28 times a second.
        r.Note(0, 0.21, _ => 125, (p, u) =>
        {
            double pulse = 0.5 + 0.5 * Math.Sin(TwoPi * 28 * 0.21 * u);
            return (0.8 * Math.Sin(p) + 0.3 * Math.Sin(2 * p)) * pulse * pulse;
        }, 0.04, 0.05, level: 0.75);
        Squeak(0.22, 1400, 0.6);
        Squeak(0.33, 1750, 0.65);
        Thump(0.44);
    }
}

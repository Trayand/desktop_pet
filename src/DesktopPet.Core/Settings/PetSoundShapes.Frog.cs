namespace DesktopPet.Core.Settings;

internal static partial class PetSoundShapes
{
    /// <summary>The frog's voice: a throaty "rib-bit"; the greeting is two of them, the second a little higher.</summary>
    private static void Frog(Renderer r, bool greet)
    {
        // A croak is a buzzy tone chopped into fast pulses (the flutter of the throat).
        void Croak(double at, double len, double f0, double f1, double level) =>
            r.Note(at, len, u => f0 + (f1 - f0) * u, (p, u) =>
            {
                double pulse = 0.5 + 0.5 * Math.Cos(TwoPi * 48 * len * u);
                return Math.Tanh(2 * Math.Sin(p) + 0.8 * Math.Sin(2 * p) + 0.5 * Math.Sin(3 * p)) * (0.25 + 0.75 * pulse);
            }, 0.012, 0.03, level: level);

        void Ribbit(double at, double pitch)
        {
            Croak(at, 0.1, 210 * pitch, 250 * pitch, 0.8);        // "rib"
            Croak(at + 0.125, 0.12, 290 * pitch, 520 * pitch, 1); // "bit"
        }

        Ribbit(0, 1);
        if (greet) Ribbit(0.29, 1.15);
    }
}

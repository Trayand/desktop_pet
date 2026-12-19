namespace DesktopPet.Core.Settings;

/// <summary>
/// The 0.2.0 sound shapes: short chiptune-ish voices and event sounds built from a few oscillator notes and seeded
/// noise. Pure and deterministic: the same kind always renders the same samples. ToneSynth normalises, fades and scales
/// the result, so only the shape matters here (values in roughly [-1, 1]).
/// </summary>
internal static partial class PetSoundShapes
{
    private const double TwoPi = 2 * Math.PI;

    public static double[] Render(ToneKind kind, int n, int sr)
    {
        var x = new double[n];
        var r = new Renderer(x, sr, Seed(kind));
        switch (kind)
        {
            case ToneKind.PickUp:
                // "Wheee": a quick rising chip squeak with a little wobble.
                r.Note(0, 0.13, u => 900 + 750 * u + 40 * Math.Sin(TwoPi * 4 * u), SoftSquare, 0.02, 0.04);
                break;
            case ToneKind.Thud:
                r.Note(0, 0.11, u => 150 * Math.Pow(0.45, u), Math.Sin, 0.012, 0.03, decay: 0.035);
                r.Noise(0, 0.05, 0.35, 0.012, 0.02, smooth: 0.08);
                break;
            case ToneKind.ThudHard:
                r.Note(0, 0.14, u => 130 * Math.Pow(0.35, u), Math.Sin, 0.012, 0.04, decay: 0.07);
                r.Noise(0, 0.08, 0.6, 0.012, 0.04, smooth: 0.06);
                r.Note(0.13, 0.07, u => 90 * Math.Pow(0.6, u), Math.Sin, 0.01, 0.03, level: 0.35, decay: 0.03); // little bounce
                break;
            case ToneKind.Grab:
                // "Got it!": two chip blips going up.
                r.Note(0, 0.07, _ => 660, SoftSquare, 0.015, 0.02);
                r.Note(0.085, 0.085, _ => 990, SoftSquare, 0.01, 0.03);
                break;
            case ToneKind.Catch:
                // "Boing": a springy rising pounce.
                r.Note(0, 0.19, u => 300 + 420 * u + 40 * Math.Sin(TwoPi * 5 * u), Math.Sin, 0.02, 0.06);
                break;
            case ToneKind.Snore:
                // A soft low rumble (in) then a tiny whistle (out).
                r.Note(0, 0.5, _ => 85, Rumble, 0.2, 0.15);
                r.Noise(0.05, 0.4, 0.25, 0.15, 0.15, smooth: 0.05);
                r.Note(0.5, 0.3, u => 520 - 170 * u, Math.Sin, 0.06, 0.12, level: 0.25);
                break;
            case ToneKind.Meow:
                r.Note(0, 0.38, MeowPitch(520, 850, 480), Meow, 0.03, 0.08);
                break;
            case ToneKind.MeowGreet:
                // "Mrrp-meow!": a short trill, then a higher meow.
                r.Note(0, 0.14, _ => 600, (p, u) => Math.Sin(p) * (0.6 + 0.4 * Math.Sin(TwoPi * 4 * u)), 0.02, 0.03, level: 0.7);
                r.Note(0.18, 0.38, MeowPitch(580, 920, 560), Meow, 0.03, 0.08);
                break;
            case ToneKind.Purr:
                // A low tone pulsed about 26 times a second, in two gentle breaths.
                r.Note(0, 0.65, _ => 110, (p, u) =>
                {
                    double pulse = 0.5 + 0.5 * Math.Sin(TwoPi * 26 * 0.65 * u);
                    double breath = 0.6 + 0.4 * Math.Abs(Math.Sin(Math.PI * 2 * u));
                    return (0.8 * Math.Sin(p) + 0.2 * Math.Sin(2 * p)) * pulse * pulse * breath;
                }, 0.08, 0.12);
                r.Noise(0, 0.65, 0.12, 0.08, 0.12, smooth: 0.04);
                break;
            case ToneKind.Squeak:
                r.Note(0, 0.14, SqueakPitch(2300), (p, _) => Math.Sin(p), 0.015, 0.03);
                break;
            case ToneKind.SqueakGreet:
                r.Note(0, 0.1, SqueakPitch(2200), (p, _) => Math.Sin(p), 0.012, 0.025);
                r.Note(0.12, 0.1, SqueakPitch(2450), (p, _) => Math.Sin(p), 0.012, 0.025);
                r.Note(0.24, 0.1, SqueakPitch(2750), (p, _) => Math.Sin(p), 0.012, 0.025);
                break;
            case ToneKind.Woof:
                // A small, friendly "wuf".
                r.Note(0, 0.19, u => 380 - 150 * u, Woof, 0.012, 0.05, decay: 0.12);
                r.Noise(0, 0.04, 0.25, 0.012, 0.02, smooth: 0.3);
                break;
            case ToneKind.WoofGreet:
                r.Note(0, 0.18, u => 400 - 140 * u, Woof, 0.012, 0.05, decay: 0.12);
                r.Noise(0, 0.04, 0.25, 0.012, 0.02, smooth: 0.3);
                r.Note(0.23, 0.2, u => 470 - 170 * u, Woof, 0.012, 0.05, decay: 0.12);
                r.Noise(0.23, 0.04, 0.25, 0.012, 0.02, smooth: 0.3);
                break;
            case ToneKind.Chirp:
                // Gecko "chk-chk": two tiny clicky chirps.
                r.Note(0, 0.05, u => 2600 + 800 * u, SoftSquare, 0.012, 0.02);
                r.Note(0.08, 0.05, u => 2700 + 800 * u, SoftSquare, 0.01, 0.02);
                break;
            case ToneKind.ChirpGreet:
                for (int k = 0; k < 4; k++)
                {
                    double f0 = 2400 + 200 * k;
                    r.Note(0.1 * k, 0.06, u => f0 + 800 * u, SoftSquare, 0.012, 0.02);
                }
                break;
            case ToneKind.Honk:
                r.Note(0, 0.26, HonkPitch(320), Honk, 0.025, 0.06);
                break;
            case ToneKind.HonkGreet:
                r.Note(0, 0.24, HonkPitch(320), Honk, 0.025, 0.05);
                r.Note(0.29, 0.25, HonkPitch(380), Honk, 0.02, 0.06);
                break;
            case ToneKind.BallSqueak:
                // A soft rubber-toy "squee": a quick up-down sine with a little wobble.
                r.Note(0, 0.12, u => 1250 + 600 * Math.Sin(Math.PI * u) + 60 * Math.Sin(TwoPi * 6 * u), Math.Sin, 0.012, 0.04);
                break;
            case ToneKind.TreatCrunch:
                // "Crunch-crunch": two short bursts of bright filtered noise with a tiny low knock under each.
                r.Noise(0, 0.08, 0.9, 0.004, 0.05, smooth: 0.55);
                r.Note(0, 0.05, u => 260 - 80 * u, Math.Sin, 0.004, 0.03, level: 0.35, decay: 0.02);
                r.Noise(0.11, 0.1, 0.8, 0.004, 0.06, smooth: 0.45);
                r.Note(0.11, 0.05, u => 230 - 70 * u, Math.Sin, 0.004, 0.03, level: 0.3, decay: 0.02);
                break;
            case ToneKind.LaserChirp:
                // A tiny excited "prrt!": a fast rising chip with a quick trill.
                r.Note(0, 0.11, u => 1500 + 1100 * u, (p, u) => SoftSquare(p, u) * (0.7 + 0.3 * Math.Sin(TwoPi * 30 * 0.11 * u)), 0.01, 0.03);
                break;
            case ToneKind.PigCall or ToneKind.PigGreet:
                Pig(r, greet: kind == ToneKind.PigGreet);
                break;
            case ToneKind.ElephantCall or ToneKind.ElephantGreet:
                Elephant(r, greet: kind == ToneKind.ElephantGreet);
                break;
            case ToneKind.TurtleCall or ToneKind.TurtleGreet:
                Turtle(r, greet: kind == ToneKind.TurtleGreet);
                break;
            case ToneKind.DuckCall or ToneKind.DuckGreet:
                Duck(r, greet: kind == ToneKind.DuckGreet);
                break;
            case ToneKind.RabbitCall or ToneKind.RabbitGreet:
                Rabbit(r, greet: kind == ToneKind.RabbitGreet);
                break;
            case ToneKind.FrogCall or ToneKind.FrogGreet:
                Frog(r, greet: kind == ToneKind.FrogGreet);
                break;
            case ToneKind.PenguinCall or ToneKind.PenguinGreet:
                Penguin(r, greet: kind == ToneKind.PenguinGreet);
                break;
            case ToneKind.OwlCall or ToneKind.OwlGreet:
                Owl(r, greet: kind == ToneKind.OwlGreet);
                break;
            case ToneKind.FoxCall or ToneKind.FoxGreet:
                Fox(r, greet: kind == ToneKind.FoxGreet);
                break;
            case ToneKind.RedPandaCall or ToneKind.RedPandaGreet:
                RedPanda(r, greet: kind == ToneKind.RedPandaGreet);
                break;
            case ToneKind.PandaCall or ToneKind.PandaGreet:
                Panda(r, greet: kind == ToneKind.PandaGreet);
                break;
            case ToneKind.MonkeyCall or ToneKind.MonkeyGreet:
                Monkey(r, greet: kind == ToneKind.MonkeyGreet);
                break;
            case ToneKind.CapybaraCall or ToneKind.CapybaraGreet:
                Capybara(r, greet: kind == ToneKind.CapybaraGreet);
                break;
            case ToneKind.HedgehogCall or ToneKind.HedgehogGreet:
                Hedgehog(r, greet: kind == ToneKind.HedgehogGreet);
                break;
            case ToneKind.SheepCall or ToneKind.SheepGreet:
                Sheep(r, greet: kind == ToneKind.SheepGreet);
                break;
            case ToneKind.OtterCall or ToneKind.OtterGreet:
                Otter(r, greet: kind == ToneKind.OtterGreet);
                break;
            case ToneKind.AxolotlCall or ToneKind.AxolotlGreet:
                Axolotl(r, greet: kind == ToneKind.AxolotlGreet);
                break;
            case ToneKind.DragonCall or ToneKind.DragonGreet:
                Dragon(r, greet: kind == ToneKind.DragonGreet);
                break;
            case ToneKind.SnakeCall or ToneKind.SnakeGreet:
                Snake(r, greet: kind == ToneKind.SnakeGreet);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
        return x;
    }

    private static int Seed(ToneKind kind) => 0x5EED + 977 * (int)kind;

    private static double SoftSquare(double p, double u) => Math.Tanh(2.5 * Math.Sin(p)) / Math.Tanh(2.5);

    private static double Rumble(double p, double u) =>
        0.6 * Math.Sin(p) + 0.3 * Math.Sin(2 * p) + 0.15 * Math.Sin(3 * p) + 0.08 * Math.Sin(5 * p);

    // Brighter in the middle: "m-EE-ow".
    private static double Meow(double p, double u)
    {
        double b = Math.Sin(Math.PI * u);
        return Math.Sin(p) + b * (0.6 * Math.Sin(2 * p) + 0.35 * Math.Sin(3 * p) + 0.2 * Math.Sin(4 * p));
    }

    private static double Woof(double p, double u) => Math.Tanh(3 * Math.Sin(p) + 0.6 * Math.Sin(2 * p));

    // Nasal and buzzy, but rounded off so it stays cute.
    private static double Honk(double p, double u) =>
        (0.7 * Math.Tanh(4 * Math.Sin(p)) + 0.3 * Math.Sin(2 * p)) * (0.85 + 0.15 * Math.Sin(TwoPi * 7 * u));

    private static Func<double, double> MeowPitch(double start, double top, double end) => u =>
    {
        double f = u < 0.35 ? start + (top - start) * (u / 0.35) : top + (end - top) * ((u - 0.35) / 0.65);
        return f * (1 + 0.01 * Math.Sin(TwoPi * 2.5 * u));
    };

    private static Func<double, double> SqueakPitch(double f0) => u =>
        (u < 0.4 ? f0 + 500 * (u / 0.4) : f0 + 500 - 700 * ((u - 0.4) / 0.6)) + 120 * Math.Sin(TwoPi * 5 * u);

    private static Func<double, double> HonkPitch(double f0) => u =>
        u < 0.3 ? f0 + 50 * (u / 0.3) : f0 + 50 - 70 * ((u - 0.3) / 0.7);

    private sealed class Renderer(double[] x, int sr, int seed)
    {
        private uint _rng = (uint)seed | 1u;

        /// <summary>Adds one oscillator note. pitch(u) and timbre(phase, u) take u = position in the note, 0..1.</summary>
        public void Note(double start, double len, Func<double, double> pitch, Func<double, double, double> timbre,
            double attack, double release, double level = 1, double decay = 0)
        {
            int s0 = (int)(start * sr), m = (int)(len * sr);
            double phase = 0;
            for (int k = 0; k < m && s0 + k < x.Length; k++)
            {
                double u = (double)k / m;
                phase += TwoPi * pitch(u) / sr;
                x[s0 + k] += level * Env(k, m, attack, release, decay) * timbre(phase, u);
            }
        }

        public void Note(double start, double len, Func<double, double> pitch, Func<double, double> wave,
            double attack, double release, double level = 1, double decay = 0) =>
            Note(start, len, pitch, (p, _) => wave(p), attack, release, level, decay);

        /// <summary>Adds seeded noise through a one-pole low-pass (smooth near 0 = darker).</summary>
        public void Noise(double start, double len, double level, double attack, double release, double smooth)
        {
            int s0 = (int)(start * sr), m = (int)(len * sr);
            double y = 0;
            for (int k = 0; k < m && s0 + k < x.Length; k++)
            {
                y += smooth * (NextNoise() - y);
                x[s0 + k] += level * 3 * y * Env(k, m, attack, release, 0);
            }
        }

        private double Env(int k, int m, double attack, double release, double decay)
        {
            double t = (double)k / sr, tl = (double)(m - 1 - k) / sr;
            double a = t >= attack ? 1 : 0.5 - 0.5 * Math.Cos(Math.PI * t / attack);
            double r = tl >= release ? 1 : 0.5 - 0.5 * Math.Cos(Math.PI * tl / release);
            double d = decay > 0 && t > attack ? Math.Exp(-(t - attack) / decay) : 1;
            return a * r * d;
        }

        private double NextNoise()
        {
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return _rng / (double)uint.MaxValue * 2 - 1;
        }
    }
}

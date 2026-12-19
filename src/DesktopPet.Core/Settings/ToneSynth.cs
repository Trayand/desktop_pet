namespace DesktopPet.Core.Settings;

/// <summary>
/// Every pet sound. The first three are the original tones; the rest are the 0.2.0 voices and event sounds, all
/// synthesised in code (<see cref="PetSoundShapes"/>). The order only fixes SoundPlayer's buffer slots.
/// </summary>
public enum ToneKind
{
    Bubble, Eat, Petting,
    // Event sounds.
    PickUp, Thud, ThudHard, Grab, Catch, Snore,
    // Species voices: a call (idle call, goose happy) and a two-part greeting (welcome back); the cat also purrs.
    Meow, MeowGreet, Purr,
    Squeak, SqueakGreet,
    Woof, WoofGreet,
    Chirp, ChirpGreet,
    Honk, HonkGreet,
    // Toys (0.3.0): the ball squeak, the treat crunch and the laser pounce chirp (the same for every pet).
    BallSqueak, TreatCrunch, LaserChirp,
    // 0.4.0 species voices.
    PigCall, PigGreet,
    ElephantCall, ElephantGreet,
    TurtleCall, TurtleGreet,
    DuckCall, DuckGreet,
    RabbitCall, RabbitGreet,
    FrogCall, FrogGreet,
    PenguinCall, PenguinGreet,
    OwlCall, OwlGreet,
    // 0.5.0 species voices.
    FoxCall, FoxGreet,
    RedPandaCall, RedPandaGreet,
    PandaCall, PandaGreet,
    MonkeyCall, MonkeyGreet,
    CapybaraCall, CapybaraGreet,
    // 0.6.0 species voices.
    HedgehogCall, HedgehogGreet,
    SheepCall, SheepGreet,
    OtterCall, OtterGreet,
    AxolotlCall, AxolotlGreet,
    DragonCall, DragonGreet,
    SnakeCall, SnakeGreet,
}

/// <summary>Code-generated pet tones as RIFF/WAVE bytes (16-bit mono 22050 Hz). Pure and deterministic (D-08).</summary>
public static class ToneSynth
{
    public const int SampleRate = 22050;
    private const int HeaderSize = 44;
    private const int FadeSamples = SampleRate / 100; // 10 ms
    private const double PeakAtFull = 0.6;

    /// <summary>The longest sound (the snore). Every sound is at most this long.</summary>
    public const int MaxDurationMs = 800;

    public static int DurationMs(ToneKind kind) => kind switch
    {
        ToneKind.Bubble => 100,
        ToneKind.Eat => 120,
        ToneKind.Petting => 150,
        ToneKind.PickUp => 130,
        ToneKind.Thud => 110,
        ToneKind.ThudHard => 200,
        ToneKind.Grab => 170,
        ToneKind.Catch => 190,
        ToneKind.Snore => 800,
        ToneKind.Meow => 380,
        ToneKind.MeowGreet => 560,
        ToneKind.Purr => 650,
        ToneKind.Squeak => 140,
        ToneKind.SqueakGreet => 340,
        ToneKind.Woof => 190,
        ToneKind.WoofGreet => 430,
        ToneKind.Chirp => 160,
        ToneKind.ChirpGreet => 400,
        ToneKind.Honk => 260,
        ToneKind.HonkGreet => 540,
        ToneKind.PigCall => 320,
        ToneKind.PigGreet => 540,
        ToneKind.ElephantCall => 320,
        ToneKind.ElephantGreet => 540,
        ToneKind.TurtleCall => 320,
        ToneKind.TurtleGreet => 540,
        ToneKind.DuckCall => 320,
        ToneKind.DuckGreet => 540,
        ToneKind.RabbitCall => 320,
        ToneKind.RabbitGreet => 540,
        ToneKind.FrogCall => 320,
        ToneKind.FrogGreet => 540,
        ToneKind.PenguinCall => 320,
        ToneKind.PenguinGreet => 540,
        ToneKind.OwlCall => 320,
        ToneKind.OwlGreet => 540,
        ToneKind.FoxCall or ToneKind.RedPandaCall or ToneKind.PandaCall or ToneKind.MonkeyCall or ToneKind.CapybaraCall => 320,
        ToneKind.FoxGreet or ToneKind.RedPandaGreet or ToneKind.PandaGreet or ToneKind.MonkeyGreet or ToneKind.CapybaraGreet => 540,
        ToneKind.HedgehogCall or ToneKind.SheepCall or ToneKind.OtterCall or ToneKind.AxolotlCall or ToneKind.DragonCall or ToneKind.SnakeCall => 320,
        ToneKind.HedgehogGreet or ToneKind.SheepGreet or ToneKind.OtterGreet or ToneKind.AxolotlGreet or ToneKind.DragonGreet or ToneKind.SnakeGreet => 540,
        ToneKind.BallSqueak => 120,
        ToneKind.TreatCrunch => 220,
        ToneKind.LaserChirp => 110,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static int SampleCount(ToneKind kind) => kind switch
    {
        // The original three keep their exact historical sample counts.
        ToneKind.Bubble => SampleRate * 100 / 1000,
        ToneKind.Eat => SampleRate * 120 / 1000,
        ToneKind.Petting => SampleRate * 150 / 1000,
        _ => SampleRate * DurationMs(kind) / 1000,
    };

    /// <summary>
    /// Peak of each sound relative to the original tones (1). Ambient sounds (snore, purr) and the soft landing stay
    /// quiet; nothing is louder than the original tones.
    /// </summary>
    public static double Gain(ToneKind kind) => kind switch
    {
        ToneKind.Snore => 0.35,
        ToneKind.Purr => 0.5,
        ToneKind.Thud => 0.55,
        ToneKind.BallSqueak or ToneKind.LaserChirp => 0.5,
        ToneKind.TurtleCall or ToneKind.TurtleGreet => 0.55,
        ToneKind.CapybaraCall or ToneKind.CapybaraGreet or ToneKind.RedPandaCall or ToneKind.RedPandaGreet => 0.6,
        ToneKind.SnakeCall or ToneKind.SnakeGreet or ToneKind.HedgehogCall or ToneKind.HedgehogGreet => 0.55,
        ToneKind.AxolotlCall or ToneKind.AxolotlGreet => 0.6,
        ToneKind.TreatCrunch => 0.6,
        ToneKind.ThudHard => 0.9,
        ToneKind.PickUp or ToneKind.Squeak or ToneKind.SqueakGreet or ToneKind.Chirp or ToneKind.ChirpGreet => 0.7,
        ToneKind.Bubble or ToneKind.Eat or ToneKind.Petting => 1.0,
        _ => 0.85,
    };

    public const int TestDurationMs = 1000;

    /// <summary>Silence before the test sweep, so a Bluetooth or HDMI device waking from idle does not swallow it.</summary>
    public const int TestLeadSilenceMs = 300;

    public const double TestStartHz = 600, TestEndHz = 1500;

    /// <summary>The test sweep's peak as a share of full scale. Fixed: the volume setting does not change it.</summary>
    public const double TestPeak = 0.5;

    /// <summary>
    /// The "Test sound" tone: silence, then a rising sweep. Not a <see cref="ToneKind"/>: it is longer than
    /// <see cref="MaxDurationMs"/> allows and no pet ever makes it.
    /// </summary>
    public static byte[] BuildTest()
    {
        int n = SampleRate * TestDurationMs / 1000;
        int lead = SampleRate * TestLeadSilenceMs / 1000;
        int m = n - lead;
        var b = Silence(n);
        double seconds = (double)m / SampleRate;
        for (int i = 0; i < m; i++)
        {
            double t = (double)i / SampleRate;
            double phase = 2 * Math.PI * (TestStartHz * t + (TestEndHz - TestStartHz) * t * t / (2 * seconds));
            short v = (short)Math.Round(Math.Sin(phase) * Edge(i, m) * TestPeak * 32767.0);
            WriteShort(b, HeaderSize + (lead + i) * 2, v);
        }
        return b;
    }

    /// <summary>A WAVE header followed by <paramref name="n"/> silent samples.</summary>
    private static byte[] Silence(int n)
    {
        int dataSize = n * 2;
        var b = new byte[HeaderSize + dataSize];
        WriteAscii(b, 0, "RIFF");
        WriteInt(b, 4, b.Length - 8);
        WriteAscii(b, 8, "WAVE");
        WriteAscii(b, 12, "fmt ");
        WriteInt(b, 16, 16);
        WriteShort(b, 20, 1);
        WriteShort(b, 22, 1);
        WriteInt(b, 24, SampleRate);
        WriteInt(b, 28, SampleRate * 2);
        WriteShort(b, 32, 2);
        WriteShort(b, 34, 16);
        WriteAscii(b, 36, "data");
        WriteInt(b, 40, dataSize);
        return b;
    }

    public static byte[] Build(ToneKind kind, int volumePercent)
    {
        int vol = Math.Clamp(volumePercent, 0, 100);
        int n = SampleCount(kind);
        var b = Silence(n);

        double amp = PeakAtFull * 32767.0 * vol / 100.0;
        if (kind <= ToneKind.Petting)
        {
            // The original three tones, byte for byte unchanged.
            for (int i = 0; i < n; i++)
            {
                double s = Wave(kind, i, n) * Edge(i, n);
                short v = (short)Math.Clamp(Math.Round(s * amp), -32767, 32767);
                WriteShort(b, HeaderSize + i * 2, v);
            }
            return b;
        }

        // New sounds: render, apply the 10 ms edge fade, normalise to a peak of 1, then scale by gain and volume.
        var x = PetSoundShapes.Render(kind, n, SampleRate);
        double peak = 0;
        for (int i = 0; i < n; i++)
        {
            x[i] *= Edge(i, n);
            peak = Math.Max(peak, Math.Abs(x[i]));
        }
        double scale = peak > 0 ? amp * Gain(kind) / peak : 0;
        for (int i = 0; i < n; i++)
        {
            short v = (short)Math.Clamp(Math.Round(x[i] * scale), -32767, 32767);
            WriteShort(b, HeaderSize + i * 2, v);
        }
        return b;
    }

    private static double Edge(int i, int n) =>
        Math.Min(1.0, Math.Min((double)i / FadeSamples, (double)(n - 1 - i) / FadeSamples));

    // Returns a value in about [-1, 1]; pure function of the sample index.
    private static double Wave(ToneKind kind, int i, int n)
    {
        double t = (double)i / SampleRate;
        switch (kind)
        {
            case ToneKind.Bubble:
            {
                // Rising blip: instantaneous frequency 600 Hz sweeping to about 900 Hz.
                double phase = 2 * Math.PI * (600.0 * t + 150.0 * t * t * SampleRate / n);
                return Math.Sin(phase);
            }
            case ToneKind.Eat:
            {
                double f = i < n / 2 ? 220.0 : 180.0; // two-note chomp
                double tt = i < n / 2 ? t : t - (double)(n / 2) / SampleRate;
                return 0.8 * Math.Sin(2 * Math.PI * f * tt) + 0.2 * Math.Sin(2 * Math.PI * f * 2 * tt);
            }
            default:
                return 0.7 * Math.Sin(2 * Math.PI * 300.0 * t) * (0.7 + 0.3 * Math.Sin(2 * Math.PI * 12.0 * t))
                     + 0.3 * Math.Sin(2 * Math.PI * 450.0 * t);
        }
    }

    private static void WriteAscii(byte[] b, int o, string s) { for (int i = 0; i < s.Length; i++) b[o + i] = (byte)s[i]; }
    private static void WriteInt(byte[] b, int o, int v) { BitConverter.TryWriteBytes(new Span<byte>(b, o, 4), v); }
    private static void WriteShort(byte[] b, int o, short v) { BitConverter.TryWriteBytes(new Span<byte>(b, o, 2), v); }
}

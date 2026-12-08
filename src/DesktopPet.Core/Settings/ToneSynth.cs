namespace DesktopPet.Core.Settings;

public enum ToneKind { Bubble, Eat, Petting }

/// <summary>Code-generated pet tones as RIFF/WAVE bytes (16-bit mono 22050 Hz). Pure and deterministic (D-08).</summary>
public static class ToneSynth
{
    public const int SampleRate = 22050;
    private const int HeaderSize = 44;
    private const int FadeSamples = SampleRate / 100; // 10 ms
    private const double PeakAtFull = 0.6;

    public static int SampleCount(ToneKind kind) => kind switch
    {
        ToneKind.Bubble => SampleRate * 100 / 1000,
        ToneKind.Eat => SampleRate * 120 / 1000,
        ToneKind.Petting => SampleRate * 150 / 1000,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static byte[] Build(ToneKind kind, int volumePercent)
    {
        int vol = Math.Clamp(volumePercent, 0, 100);
        int n = SampleCount(kind);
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

        double amp = PeakAtFull * 32767.0 * vol / 100.0;
        for (int i = 0; i < n; i++)
        {
            double env = Math.Min(1.0, Math.Min((double)i / FadeSamples, (double)(n - 1 - i) / FadeSamples));
            double s = Wave(kind, i, n) * env;
            short v = (short)Math.Clamp(Math.Round(s * amp), -32767, 32767);
            WriteShort(b, HeaderSize + i * 2, v);
        }
        return b;
    }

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

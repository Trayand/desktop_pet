using DesktopPet.Core.Logging;
using DesktopPet.Core.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Plays the code-generated pet tones (D-08) through PlaySound from pinned in-memory WAV buffers.
/// OFF by default. Buffers live on the pinned object heap and are never freed while a sound may be
/// playing: playback is stopped (PlaySound(null)) before any buffer is rebuilt (Pitfall 13, T-15).
/// </summary>
public sealed unsafe class SoundPlayer : IDisposable
{
    private readonly Action<byte[]?> _backend;
    private readonly byte[][] _buffers = new byte[3][];
    private bool _disposed;
    private bool _warned;

    /// <param name="backend">Test seam: receives the WAV array to play, or null to stop. Null uses the real PlaySound.</param>
    public SoundPlayer(Action<byte[]?>? backend = null)
    {
        _backend = backend ?? RealBackend;
        Volume = 50;
        Rebuild();
    }

    public bool Enabled { get; private set; }

    public int Volume { get; private set; }

    public void Configure(bool enabled, int volumePercent)
    {
        try
        {
            if (_disposed) return;
            int vol = Math.Clamp(volumePercent, 0, 100);
            bool volumeChanged = vol != Volume;
            bool turnedOff = Enabled && !enabled;
            if (volumeChanged || turnedOff) _backend(null);
            Enabled = enabled;
            if (volumeChanged)
            {
                Volume = vol;
                Rebuild();
            }
        }
        catch (Exception ex) { Warn(ex); }
    }

    public void Play(ToneKind kind)
    {
        try
        {
            if (_disposed || !Enabled || Volume <= 0) return;
            _backend(_buffers[(int)kind]);
        }
        catch (Exception ex) { Warn(ex); }
    }

    public void Stop()
    {
        try { _backend(null); }
        catch (Exception ex) { Warn(ex); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        Stop();
        _disposed = true;
    }

    private void Rebuild()
    {
        foreach (var kind in new[] { ToneKind.Bubble, ToneKind.Eat, ToneKind.Petting })
        {
            var wav = ToneSynth.Build(kind, Volume);
            var pinned = GC.AllocateArray<byte>(wav.Length, pinned: true);
            wav.CopyTo(pinned, 0);
            _buffers[(int)kind] = pinned;
        }
    }

    private void Warn(Exception ex)
    {
        if (_warned) return;
        _warned = true;
        try { LocalLog.Default.Write("WARN", "Sound playback failed: " + ex.GetType().Name); }
        catch { /* never fatal */ }
    }

    private static void RealBackend(byte[]? wav)
    {
        if (wav is null)
        {
            PInvoke.PlaySound(default(PCWSTR), default(HMODULE), 0);
            return;
        }
        fixed (byte* p = wav)
        {
            PInvoke.PlaySound(new PCWSTR((char*)p), default(HMODULE),
                SND_FLAGS.SND_MEMORY | SND_FLAGS.SND_ASYNC | SND_FLAGS.SND_NODEFAULT);
        }
    }
}

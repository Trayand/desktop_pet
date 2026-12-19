using DesktopPet.Core.Logging;
using DesktopPet.Core.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Plays the code-generated pet tones (D-08) through PlaySound from pinned in-memory WAV buffers.
/// PlaySound is asynchronous and plays one sound at a time: a newer sound replaces the one playing (newest wins).
/// OFF by default. Buffers live on the pinned object heap and are never freed while a sound may be
/// playing: playback is stopped (PlaySound(null)) before any buffer is rebuilt (Pitfall 13, T-15).
/// </summary>
public sealed unsafe class SoundPlayer : IDisposable
{
    private readonly Action<byte[]?> _backend;
    private readonly byte[]?[] _buffers = new byte[Enum.GetValues<ToneKind>().Length][];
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
            if ((uint)kind >= (uint)_buffers.Length) return;
            _backend(_buffers[(int)kind] ??= Pin(ToneSynth.Build(kind, Volume)));
        }
        catch (Exception ex) { Warn(ex); }
    }

    /// <summary>
    /// 0.4.1: the "Test sound" button. Plays a pet's voice (<see cref="ToneSynth.BuildTest"/>, fixed level) now, whatever
    /// the on/off switch, the volume or the silence gates say, and reports whether Windows accepted it. Uses the real
    /// PlaySound (never the test seam) so the answer is about this PC.
    /// </summary>
    public bool PlayTest(ToneKind voice)
    {
        try
        {
            if (_disposed) return false;
            if ((uint)voice >= (uint)_testBuffers.Length) return false;
            // Kept: a buffer must stay alive while it plays.
            return RealPlay(_testBuffers[(int)voice] ??= Pin(ToneSynth.BuildTest(voice)));
        }
        catch (Exception ex) { Warn(ex); return false; }
    }

    private readonly byte[]?[] _testBuffers = new byte[Enum.GetValues<ToneKind>().Length][];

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

    /// <summary>
    /// Drops every built buffer; each sound is rebuilt at the current volume the first time it plays (so sounds that
    /// are off cost no memory). Only called after playback was stopped, or before anything played.
    /// </summary>
    private void Rebuild() => Array.Clear(_buffers);

    private static byte[] Pin(byte[] wav)
    {
        var pinned = GC.AllocateArray<byte>(wav.Length, pinned: true);
        wav.CopyTo(pinned, 0);
        return pinned;
    }

    private void Warn(Exception ex)
    {
        if (_warned) return;
        _warned = true;
        try { LocalLog.Default.Write("WARN", "Sound playback failed: " + ex.GetType().Name); }
        catch { /* never fatal */ }
    }

    private static bool _warnedRefused;

    private static void RealBackend(byte[]? wav)
    {
        if (wav is null)
        {
            PInvoke.PlaySound(default(PCWSTR), default(HMODULE), 0);
            return;
        }
        // 0.4.1: a refused sound used to vanish without a trace. Log it once (no content, no names).
        if (!RealPlay(wav) && !_warnedRefused)
        {
            _warnedRefused = true;
            try { LocalLog.Default.Write("WARN", "Windows refused to play a sound (PlaySound returned false)"); }
            catch { /* never fatal */ }
        }
    }

    private static bool RealPlay(byte[] wav)
    {
        fixed (byte* p = wav)
        {
            return PInvoke.PlaySound(new PCWSTR((char*)p), default(HMODULE),
                SND_FLAGS.SND_MEMORY | SND_FLAGS.SND_ASYNC | SND_FLAGS.SND_NODEFAULT).Value != 0;
        }
    }
}

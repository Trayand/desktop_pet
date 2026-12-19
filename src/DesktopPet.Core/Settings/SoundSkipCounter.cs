namespace DesktopPet.Core.Settings;

/// <summary>
/// How many sounds were skipped in this session, and why (counts only, no content). Sounds that are off are not
/// skipped sounds, so Off and VolumeZero are never counted. Not thread-safe (UI thread only).
/// </summary>
public sealed class SoundSkipCounter
{
    private readonly int[] _counts = new int[Enum.GetValues<SoundSilence>().Length];
    private int _written, _reported;

    /// <summary>The most lines written while the app keeps running (each "Open logs folder" press asks for one).</summary>
    public const int MaxLinesWhileRunning = 5;

    public void Note(SoundSilence reason)
    {
        if (reason is SoundSilence.None or SoundSilence.Off or SoundSilence.VolumeZero) return;
        _counts[(int)reason]++;
    }

    /// <summary>
    /// The log line with the session's totals so far, or null when there is nothing new since the last line. While the
    /// app keeps running at most <see cref="MaxLinesWhileRunning"/> lines are given; <paramref name="closing"/> (quit
    /// or end of the Windows session) is never refused by that cap.
    /// </summary>
    public string? TakeSummary(bool closing)
    {
        var total = _counts.Sum();
        if (total == _reported || (!closing && _written >= MaxLinesWhileRunning)) return null;
        _reported = total;
        if (!closing) _written++;
        var parts = Enum.GetValues<SoundSilence>()
            .Where(r => _counts[(int)r] > 0)
            .Select(r => $"{Label(r)} {_counts[(int)r]}");
        return $"Sounds skipped this session: {total} ({string.Join(", ", parts)})";
    }

    private static string Label(SoundSilence r) => r switch
    {
        SoundSilence.FullscreenApp => "full-screen app",
        SoundSilence.Paused => "paused",
        SoundSilence.SystemPaused => "locked or display off",
        SoundSilence.PetHidden => "pet hidden",
        SoundSilence.Remote => "remote session",
        SoundSilence.MinGap => "too close together",
        _ => r.ToString(),
    };
}

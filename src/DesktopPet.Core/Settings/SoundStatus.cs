namespace DesktopPet.Core.Settings;

/// <summary>
/// The Windows default output device as the status line needs it. Volumes run from 0 to 1. A null field could not be
/// read; <see cref="HasDevice"/> false means Windows has no output device. The name is for Settings only, never the log.
/// </summary>
public sealed record AudioOutputState(
    bool HasDevice,
    string? DeviceName = null,
    bool? DeviceMuted = null,
    float? DeviceVolume = null,
    bool? AppMuted = null,
    float? AppVolume = null);

/// <summary>The sound lines in Settings, as pure functions of the gate's reason and the output device.</summary>
public static class SoundStatus
{
    private const float Silent = 0.001f;

    /// <param name="reason">The sound gate's answer (<see cref="SoundGate.Check"/>).</param>
    /// <param name="audio">The output device, or null when it was not or could not be read.</param>
    /// <param name="screens">Where the full-screen app is (<see cref="ScreenNames"/>), or null when unknown.</param>
    public static string Text(SoundSilence reason, AudioOutputState? audio, string? screens = null)
    {
        var line = reason switch
        {
            SoundSilence.Off => "Sounds are off. Switch Play sounds on.",
            SoundSilence.VolumeZero => "The volume is 0.",
            SoundSilence.FullscreenApp => "Silent for now: a full-screen app is in front"
                + (string.IsNullOrEmpty(screens) ? "." : $" on {screens}."),
            SoundSilence.Paused or SoundSilence.SystemPaused => "Silent for now: paused, locked or the display is off.",
            SoundSilence.PetHidden => "Silent for now: the pets are hidden.",
            SoundSilence.Remote => "Silent: this is a remote desktop session.",
            _ => "Sounds are on. Pets make a sound when you pet them, pick them up or drop them, and sometimes on their own (a few minutes apart).",
        };
        if (audio is null) return line;
        var problem = Problem(audio);
        if (reason == SoundSilence.None && problem is not null)
            line = "Sounds are on, but you will not hear them.";
        return Join(line, Device(audio), problem);
    }

    /// <summary>The line after "Test sound": whether Windows took the sound, and where it went.</summary>
    public static string TestResult(bool accepted, AudioOutputState? audio)
    {
        if (!accepted) return "Windows would not play the sound. Check your output device and the Windows sound settings.";
        var problem = audio is null ? null : Problem(audio);
        return Join("Played a test sound.", audio is null ? null : Device(audio),
            problem ?? "If you heard nothing, check the Windows volume mixer for this app and your output device.");
    }

    /// <summary>
    /// The screens with a full-screen app, in plain words: "the main screen", "screen 2 (left of the main screen)".
    /// Null when none of the indexes is a known monitor.
    /// </summary>
    public static string? ScreenNames(IReadOnlyList<MonitorInfo> monitors, IReadOnlySet<int> fullscreen)
    {
        var main = monitors.FirstOrDefault(m => m.IsPrimary);
        var names = monitors.Where(m => fullscreen.Contains(m.Index))
            .OrderByDescending(m => m.IsPrimary).ThenBy(m => m.Index)
            .Select(m => m.IsPrimary ? "the main screen" : $"screen {m.Index + 1}{Side(m, main)}")
            .ToList();
        return names.Count == 0 ? null : string.Join(" and ", names);
    }

    private static string Side(MonitorInfo m, MonitorInfo? main)
    {
        if (main is null) return "";
        if (m.Bounds.Right <= main.Bounds.Left) return " (left of the main screen)";
        if (m.Bounds.Left >= main.Bounds.Right) return " (right of the main screen)";
        if (m.Bounds.Bottom <= main.Bounds.Top) return " (above the main screen)";
        if (m.Bounds.Top >= main.Bounds.Bottom) return " (below the main screen)";
        return "";
    }

    private static string? Device(AudioOutputState a) =>
        !a.HasDevice ? null : string.IsNullOrWhiteSpace(a.DeviceName) ? null : $"Output: {a.DeviceName}.";

    /// <summary>What on the Windows side keeps the app silent, or null.</summary>
    private static string? Problem(AudioOutputState a)
    {
        if (!a.HasDevice) return "Windows has no output device.";
        var parts = new List<string>(2);
        if (a.DeviceMuted == true) parts.Add("The output device is muted.");
        else if (a.DeviceVolume < Silent) parts.Add("The output device's volume is 0.");
        if (a.AppMuted == true) parts.Add("This app is muted in the Windows volume mixer.");
        else if (a.AppVolume < Silent) parts.Add("This app's volume in the Windows volume mixer is 0.");
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    private static string Join(params string?[] parts) => string.Join(" ", parts.Where(p => p is not null));
}

namespace DesktopPet.Core.Settings;

/// <summary>Locked first-run copy (D-14). Pure strings; the window binds to them.</summary>
public static class FirstRunCopy
{
    public const string Heading = "Hi, I'm your Desktop Pet!";
    public const string GotIt = "Got it";
    public const string OpenSettings = "Open settings";
    public const double DelaySeconds = 1.5;
    /// <summary>ADR 0019: the label of the sound checkbox. Its own control, not a bullet.</summary>
    public const string SoundCheckbox = "Let your pets make little sounds";
    public const string UpdateBullet = "I check for updates in the background; you can turn that off in Settings.";

    public static IReadOnlyList<string> Bullets(string? panicComboText)
    {
        var last = string.IsNullOrWhiteSpace(panicComboText)
            ? "Want me gone right now? Open Settings to set a panic hotkey."
            : $"Want me gone right now? Press {panicComboText} and I hide instantly.";
        return new[]
        {
            "Click me to say hello, drag me to carry me around, and click my bowl to feed me.",
            "Click my tray icon (bottom right, maybe under the ^ arrow) for Pause, Hide, Feed and Settings.",
            "To quit, use the tray menu, then Quit. I'll ask first.",
            "Pranks are opt-in and off by default.",
            "Sometimes I'll dodge a click for fun. Turn that off in Settings.",
            UpdateBullet,
            last,
        };
    }
}

public static class FirstRunPolicy
{
    public static bool ShouldShow(bool firstRunDone) => !firstRunDone;
}

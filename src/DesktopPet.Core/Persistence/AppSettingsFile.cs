namespace DesktopPet.Core.Persistence;

/// <summary>Sound preferences (D-12). Off by default.</summary>
public sealed record SoundSettings(bool Enabled = false, int Volume = 50);

/// <summary>
/// Prank toggles (D-15) plus per-kind first-enable acknowledgements (D-06). A toggle stays true only when
/// <see cref="SettingsMigration.Normalize"/> finds the kind implemented, verified on this PC and acknowledged.
/// Ack fields are additive: absent in older files, they load as false (schema stays 2).
/// </summary>
public sealed record PrankSettings(
    bool Icons = false, bool Cursor = false, bool Windows = false,
    bool IconsAck = false, bool CursorAck = false, bool WindowsAck = false);

/// <summary>Settings schema v2 (D-22). Absent fields take these defaults, so a v1 file deserialises cleanly.</summary>
public sealed record AppSettingsFile(
    int SchemaVersion,
    bool ConfirmQuit = true,
    bool FirstRunDone = false,
    int PetScale = 100,
    string Activity = "normal",
    bool Bubbles = true,
    bool Chase = true,
    SoundSettings? Sound = null,
    string? Skin = null,
    string? PanicHotkey = "Ctrl+Alt+Shift+P",
    bool StartWithWindows = false,
    PrankSettings? Pranks = null,
    bool AutoUpdate = true,
    bool ExpressiveAnimations = true,
    bool PlayfulDodge = true,    // D-01: playful dodge is opt-out
    bool ReactTimeOfDay = true,  // D-06: time-of-day reactions on by default
    bool ReactBattery = true,    // D-07: battery reactions on by default
    bool ReactWindows = false,   // D-08: window reactions are opt-in
    string Movement = MovementModes.TaskbarSetting) // where the pet walks: "taskbar" (platformer, default) or "desktop"
{
    public const int CurrentSchema = 2;

    public static AppSettingsFile Defaults { get; } =
        new(CurrentSchema, Sound: new SoundSettings(), Pranks: new PrankSettings());
}

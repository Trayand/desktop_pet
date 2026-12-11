namespace DesktopPet.Core;

/// <summary>
/// Where the pet walks. <see cref="Platform"/> is the original platformer (gravity, taskbar and window tops, climbing,
/// jumping) and stays the default. <see cref="FreeRoam"/> is top-down free roaming over the whole work area: no gravity,
/// no window surfaces, straight-line walks to random spots.
/// </summary>
public enum MovementMode { Platform, FreeRoam }

/// <summary>Settings text for <see cref="MovementMode"/>: "taskbar" (default) or "desktop". Anything else is the default.</summary>
public static class MovementModes
{
    public const string TaskbarSetting = "taskbar", DesktopSetting = "desktop";

    public static MovementMode Parse(string? text) =>
        string.Equals(text?.Trim(), DesktopSetting, StringComparison.OrdinalIgnoreCase) ? MovementMode.FreeRoam : MovementMode.Platform;

    public static string ToSetting(MovementMode mode) => mode == MovementMode.FreeRoam ? DesktopSetting : TaskbarSetting;
}

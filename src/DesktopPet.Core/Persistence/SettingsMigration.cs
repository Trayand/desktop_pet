using DesktopPet.Core.Prank;
using DesktopPet.Core.Settings;

namespace DesktopPet.Core.Persistence;

/// <summary>Pure v1 to v2 upgrade plus clamping of every field (D-22, ASVS V5). No IO, no logging.</summary>
public static class SettingsMigration
{
    /// <summary>
    /// Phase 7 lifts the Phase 6 blanket prank force per kind, only when the kind is implemented, verified
    /// on this PC and acknowledged (D-15). <paramref name="verified"/> and <paramref name="implemented"/>
    /// are test seams; null means the real PrankVerification / PrankGate (inert constants).
    /// </summary>
    public static AppSettingsFile Normalize(
        AppSettingsFile raw, Func<PrankKind, bool>? verified = null, Func<PrankKind, bool>? implemented = null)
    {
        verified ??= PrankVerification.IsVerified;
        implemented ??= PrankGate.IsImplemented;
        var p = raw.Pranks ?? new PrankSettings();
        bool On(PrankKind k, bool flag, bool ack) => flag && ack && implemented(k) && verified(k);

        string? hotkey = raw.PanicHotkey is null
            ? null
            : HotkeyCombo.TryParse(raw.PanicHotkey, out var combo) ? combo.Format() : HotkeyCombo.Default.Format();
        var volume = Math.Clamp(raw.Sound?.Volume ?? 50, 0, 100);
        var activity = ActivityProfile.Parse(raw.Activity) switch
        {
            ActivityLevel.Calm => "calm",
            ActivityLevel.Chaotic => "chaotic",
            _ => "normal",
        };
        return raw with
        {
            SchemaVersion = AppSettingsFile.CurrentSchema,
            PetScale = ScalePolicy.NormalizeUserPercent(raw.PetScale),
            Activity = activity,
            Movement = MovementModes.ToSetting(MovementModes.Parse(raw.Movement)),
            Sound = new SoundSettings(raw.Sound?.Enabled ?? false, volume),
            Skin = SkinNames.IsValid(raw.Skin) ? raw.Skin : null,
            PanicHotkey = hotkey,
            Pranks = new PrankSettings(
                On(PrankKind.Icons, p.Icons, p.IconsAck),
                On(PrankKind.Cursor, p.Cursor, p.CursorAck),
                On(PrankKind.Windows, p.Windows, p.WindowsAck),
                p.IconsAck, p.CursorAck, p.WindowsAck),
        };
    }
}

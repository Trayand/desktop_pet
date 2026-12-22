using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesktopPet.Core.Persistence;

/// <summary>
/// A switch that is on by default: JSON <c>false</c> is off, <c>true</c> is on, and anything else (a string, a number, null,
/// an object) is read as on instead of failing the whole settings file. Written as a plain bool.
/// </summary>
public sealed class OnUnlessFalseConverter : JsonConverter<bool>
{
    public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.False: return false;
            case JsonTokenType.True: return true;
            default:
                reader.Skip();
                return true;
        }
    }

    public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) => writer.WriteBooleanValue(value);
}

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
    string Movement = MovementModes.TaskbarSetting, // where the pet walks: "taskbar" (platformer, default) or "desktop"
    [property: JsonConverter(typeof(OnUnlessFalseConverter))]
    bool ReactToWork = true,     // "React to how you work": on by default; only a literal false turns it off
    [property: JsonConverter(typeof(OnUnlessFalseConverter))]
    bool PetsPlayTogether = true, // the play-together switch (pets play with each other): on by default; only a literal false turns it off
    [property: JsonConverter(typeof(OnUnlessFalseConverter))]
    bool ShowHouse = true,       // 0.3.1: the house can be hidden
    [property: JsonConverter(typeof(OnUnlessFalseConverter))]
    bool ShowBowl = true,        // 0.3.1: the food bowl can be hidden (it still appears while it holds food)
    bool BalloonHouse = false,   // 0.4.0: the house floats on balloons while a pet sleeps inside
    [property: JsonConverter(typeof(OnUnlessFalseConverter))]
    bool ReachWindows = true)    // ADR 0026 (0.8.0): the go-up-onto-windows switch (flights, later window climbs): on by default; only a literal false turns it off
{
    public const int CurrentSchema = 2;

    public static AppSettingsFile Defaults { get; } =
        new(CurrentSchema, Sound: new SoundSettings(), Pranks: new PrankSettings());
}

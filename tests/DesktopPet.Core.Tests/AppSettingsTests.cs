using System.Text.Json;
using System.Text.RegularExpressions;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class AppSettingsTests
{
    private static AppSettingsFile N(AppSettingsFile f) => SettingsMigration.Normalize(f);

    [Fact]
    public void Defaults_are_fresh_install_values()
    {
        var d = AppSettingsFile.Defaults;
        d.SchemaVersion.ShouldBe(2);
        d.ConfirmQuit.ShouldBeTrue();
        d.FirstRunDone.ShouldBeFalse();
        d.PetScale.ShouldBe(100);
        d.Activity.ShouldBe("normal");
        d.Bubbles.ShouldBeTrue();
        d.Chase.ShouldBeTrue();
        d.Sound.ShouldBe(new SoundSettings(false, 50));
        d.Skin.ShouldBeNull();
        d.PanicHotkey.ShouldBe("Ctrl+Alt+Shift+P");
        d.StartWithWindows.ShouldBeFalse();
        d.Pranks.ShouldBe(new PrankSettings(false, false, false));
    }

    [Fact]
    public void ExpressiveAnimations_defaults_true_and_schema_stays_2()
    {
        AppSettingsFile.Defaults.ExpressiveAnimations.ShouldBeTrue();
        AppSettingsFile.CurrentSchema.ShouldBe(2);
        var bare = JsonSerializer.Deserialize("{\"schemaVersion\":2}", DesktopPetJsonContext.Default.AppSettingsFile)!;
        bare.ExpressiveAnimations.ShouldBeTrue();
        var phase8 = JsonSerializer.Deserialize(
            "{\"schemaVersion\":2,\"confirmQuit\":false,\"petScale\":150,\"autoUpdate\":false,\"startWithWindows\":true}",
            DesktopPetJsonContext.Default.AppSettingsFile)!;
        phase8.ExpressiveAnimations.ShouldBeTrue();
        N(phase8).ExpressiveAnimations.ShouldBeTrue();
        N(phase8).SchemaVersion.ShouldBe(2);
    }

    [Fact]
    public void ExpressiveAnimations_false_round_trips_camelCase_and_normalize_leaves_it()
    {
        var f = JsonSerializer.Deserialize("{\"schemaVersion\":2,\"expressiveAnimations\":false}", DesktopPetJsonContext.Default.AppSettingsFile)!;
        f.ExpressiveAnimations.ShouldBeFalse();
        N(f).ExpressiveAnimations.ShouldBeFalse();
        N(AppSettingsFile.Defaults).ExpressiveAnimations.ShouldBeTrue();
        var json = JsonSerializer.Serialize(f, DesktopPetJsonContext.Default.AppSettingsFile);
        Regex.IsMatch(json, "\"expressiveAnimations\":\\s*false").ShouldBeTrue();
        JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile)!.ExpressiveAnimations.ShouldBeFalse();
    }

    [Fact]
    public void Phase10_flags_default_and_absent_fields_load_defaults_schema_stays_2()
    {
        var d = AppSettingsFile.Defaults;
        d.PlayfulDodge.ShouldBeTrue();
        d.ReactTimeOfDay.ShouldBeTrue();
        d.ReactBattery.ShouldBeTrue();
        d.ReactWindows.ShouldBeFalse();
        d.SchemaVersion.ShouldBe(2);
        AppSettingsFile.CurrentSchema.ShouldBe(2);
        foreach (var json in new[] { "{\"schemaVersion\":2}", "{\"schemaVersion\":2,\"expressiveAnimations\":false}" })
        {
            var f = JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile)!;
            f.PlayfulDodge.ShouldBeTrue();
            f.ReactTimeOfDay.ShouldBeTrue();
            f.ReactBattery.ShouldBeTrue();
            f.ReactWindows.ShouldBeFalse();
            N(f).SchemaVersion.ShouldBe(2);
        }
    }

    [Fact]
    public void Phase10_flags_flipped_round_trip_camelCase_and_normalize_leaves_them()
    {
        var f = JsonSerializer.Deserialize(
            "{\"schemaVersion\":2,\"playfulDodge\":false,\"reactTimeOfDay\":false,\"reactBattery\":false,\"reactWindows\":true}",
            DesktopPetJsonContext.Default.AppSettingsFile)!;
        f.PlayfulDodge.ShouldBeFalse();
        f.ReactTimeOfDay.ShouldBeFalse();
        f.ReactBattery.ShouldBeFalse();
        f.ReactWindows.ShouldBeTrue();
        var n = N(f);
        n.PlayfulDodge.ShouldBeFalse();
        n.ReactTimeOfDay.ShouldBeFalse();
        n.ReactBattery.ShouldBeFalse();
        n.ReactWindows.ShouldBeTrue();
        n.SchemaVersion.ShouldBe(2);
        var json = JsonSerializer.Serialize(f, DesktopPetJsonContext.Default.AppSettingsFile);
        Regex.IsMatch(json, "\"playfulDodge\":\\s*false").ShouldBeTrue();
        Regex.IsMatch(json, "\"reactTimeOfDay\":\\s*false").ShouldBeTrue();
        Regex.IsMatch(json, "\"reactBattery\":\\s*false").ShouldBeTrue();
        Regex.IsMatch(json, "\"reactWindows\":\\s*true").ShouldBeTrue();
        var back = JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile)!;
        back.PlayfulDodge.ShouldBeFalse();
        back.ReactWindows.ShouldBeTrue();
    }

    [Fact]
    public void V1_json_gets_defaults_and_upgrades()
    {
        var raw = JsonSerializer.Deserialize("{\"schemaVersion\":1,\"confirmQuit\":false}", DesktopPetJsonContext.Default.AppSettingsFile)!;
        raw.PetScale.ShouldBe(100);
        var n = N(raw);
        n.SchemaVersion.ShouldBe(2);
        n.ConfirmQuit.ShouldBeFalse();
        n.Bubbles.ShouldBeTrue();
    }

    [Fact]
    public void Json_round_trip_keeps_every_field()
    {
        var f = new AppSettingsFile(2, false, true, 150, "chaotic", false, false, new SoundSettings(true, 80), "calico", "Ctrl+Alt+P", true, new PrankSettings());
        var json = JsonSerializer.Serialize(f, DesktopPetJsonContext.Default.AppSettingsFile);
        JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile).ShouldBe(f);
    }

    [Theory]
    [InlineData(999, 150)]
    [InlineData(200, 150)]
    [InlineData(120, 120)]
    [InlineData(45, 50)]
    [InlineData(-5, 100)]
    [InlineData(150, 150)]
    public void PetScale_clamps_to_preset(int input, int expected) =>
        N(AppSettingsFile.Defaults with { PetScale = input }).PetScale.ShouldBe(expected);

    [Theory]
    [InlineData("WILD", "normal")]
    [InlineData("Chaotic", "chaotic")]
    [InlineData("calm", "calm")]
    public void Activity_clamps(string input, string expected) =>
        N(AppSettingsFile.Defaults with { Activity = input }).Activity.ShouldBe(expected);

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(250, 100)]
    [InlineData(40, 40)]
    public void Volume_clamps(int input, int expected) =>
        N(AppSettingsFile.Defaults with { Sound = new SoundSettings(true, input) }).Sound!.Volume.ShouldBe(expected);

    [Fact]
    public void Null_sound_gets_defaults() =>
        N(AppSettingsFile.Defaults with { Sound = null }).Sound.ShouldBe(new SoundSettings(false, 50));

    [Fact]
    public void Skin_allowlisted()
    {
        N(AppSettingsFile.Defaults with { Skin = "Bad Name" }).Skin.ShouldBeNull();
        N(AppSettingsFile.Defaults with { Skin = "calico" }).Skin.ShouldBe("calico");
    }

    [Fact]
    public void Hotkey_garbage_defaults_valid_is_canonical_null_stays_null()
    {
        N(AppSettingsFile.Defaults with { PanicHotkey = "garbage" }).PanicHotkey.ShouldBe("Ctrl+Alt+Shift+P");
        N(AppSettingsFile.Defaults with { PanicHotkey = "ctrl+alt+p" }).PanicHotkey.ShouldBe("Ctrl+Alt+P");
        var raw = JsonSerializer.Deserialize("{\"schemaVersion\":2,\"panicHotkey\":null}", DesktopPetJsonContext.Default.AppSettingsFile)!;
        N(raw).PanicHotkey.ShouldBeNull();
    }

    [Fact]
    public void Pranks_false_without_ack_true_only_with_ack_and_verified()
    {
        // Real constants (true since the owner decision of 2026-12-11): a flag without its ack is always false,
        // a flag with its ack stays on, acks kept as given.
        N(AppSettingsFile.Defaults with { Pranks = new PrankSettings(true, true, true) }).Pranks
            .ShouldBe(new PrankSettings(false, false, false));
        N(AppSettingsFile.Defaults with { Pranks = new PrankSettings(true, true, true, true, true, true) }).Pranks
            .ShouldBe(new PrankSettings(true, true, true, true, true, true));

        // Seam: verified + implemented, flag true only with its own ack, kinds independent.
        Func<PrankKind, bool> all = _ => true;
        var raw = AppSettingsFile.Defaults with { Pranks = new PrankSettings(true, true, true, IconsAck: true) };
        SettingsMigration.Normalize(raw, all, all).Pranks
            .ShouldBe(new PrankSettings(true, false, false, true, false, false));
        // Verified but not implemented stays false.
        SettingsMigration.Normalize(raw, all, _ => false).Pranks!.Icons.ShouldBeFalse();
        // Real verified constant (true by owner decision) with its ack: on; without its ack: off.
        SettingsMigration.Normalize(raw, null, all).Pranks!.Icons.ShouldBeTrue();
        SettingsMigration.Normalize(raw, null, all).Pranks!.Cursor.ShouldBeFalse();
        // Implemented but unverified stays false.
        SettingsMigration.Normalize(raw, _ => false, all).Pranks!.Icons.ShouldBeFalse();
    }

    [Fact]
    public void Defaults_prank_acks_are_false() =>
        AppSettingsFile.Defaults.Pranks.ShouldBe(new PrankSettings(false, false, false, false, false, false));

    [Fact]
    public void Unknown_keys_ignored() =>
        JsonSerializer.Deserialize("{\"schemaVersion\":2,\"zzz\":5}", DesktopPetJsonContext.Default.AppSettingsFile).ShouldNotBeNull();

    [Fact]
    public void Wrong_json_type_throws() =>
        Should.Throw<JsonException>(() => JsonSerializer.Deserialize("{\"schemaVersion\":2,\"petScale\":\"abc\"}", DesktopPetJsonContext.Default.AppSettingsFile));

    [Fact]
    public void Normalize_idempotent()
    {
        var x = AppSettingsFile.Defaults with { PetScale = 999, Activity = "WILD", PanicHotkey = "ctrl+alt+p", Skin = "x y" };
        N(N(x)).ShouldBe(N(x));
    }

    [Fact]
    public void AutoUpdate_defaults_true_and_schema_stays_2()
    {
        AppSettingsFile.Defaults.AutoUpdate.ShouldBeTrue();
        AppSettingsFile.CurrentSchema.ShouldBe(2);
        N(AppSettingsFile.Defaults).AutoUpdate.ShouldBeTrue();
    }

    [Fact]
    public void AutoUpdate_false_survives_normalize_and_json_round_trip()
    {
        var f = N(AppSettingsFile.Defaults with { AutoUpdate = false });
        f.AutoUpdate.ShouldBeFalse();
        var json = JsonSerializer.Serialize(f, DesktopPetJsonContext.Default.AppSettingsFile);
        var back = JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile)!;
        N(back).AutoUpdate.ShouldBeFalse();
        N(back).SchemaVersion.ShouldBe(2);
    }
}

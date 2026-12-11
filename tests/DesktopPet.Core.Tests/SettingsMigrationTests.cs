using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class SettingsMigrationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-mig-" + Guid.NewGuid().ToString("N"));
    private string P => Path.Combine(_dir, "settings.json");

    public SettingsMigrationTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    [Fact]
    public void V2_without_ack_fields_loads_with_acks_false_and_schema_2()
    {
        File.WriteAllText(P, "{\"schemaVersion\":2,\"pranks\":{\"icons\":true}}");
        var s = new StateStore(_dir).LoadSettings();
        s.SchemaVersion.ShouldBe(2);
        s.Pranks.ShouldBe(new PrankSettings(false, false, false, false, false, false));
    }

    [Fact]
    public void V1_upgrades_in_memory_without_rewrite()
    {
        const string json = "{\"schemaVersion\":1,\"confirmQuit\":false}";
        File.WriteAllText(P, json);
        var s = new StateStore(_dir).LoadSettings();
        s.ConfirmQuit.ShouldBeFalse();
        s.SchemaVersion.ShouldBe(2);
        s.PetScale.ShouldBe(100);
        File.ReadAllText(P).ShouldBe(json);
        File.Exists(P + ".bad").ShouldBeFalse();
    }

    [Fact]
    public void Future_schema_loads_defaults_and_is_untouched()
    {
        const string json = "{\"schemaVersion\":99,\"confirmQuit\":false,\"petScale\":200}";
        File.WriteAllText(P, json);
        var store = new StateStore(_dir);
        var s = store.LoadSettings();
        s.ConfirmQuit.ShouldBeTrue();
        s.PetScale.ShouldBe(100);
        store.SettingsFromFutureSchema.ShouldBeTrue();
        File.ReadAllText(P).ShouldBe(json);
        File.Exists(P + ".bad").ShouldBeFalse();
    }

    [Fact]
    public void Future_schema_backup_made_once_before_first_save()
    {
        const string json = "{\"schemaVersion\":99,\"confirmQuit\":false}";
        File.WriteAllText(P, json);
        var store = new StateStore(_dir);
        store.LoadSettings();
        store.SaveSettings(AppSettingsFile.Defaults with { PetScale = 150 });
        var bak = P + ".v99.bak";
        File.ReadAllText(bak).ShouldBe(json);
        store.SettingsFromFutureSchema.ShouldBeFalse();
        store.SaveSettings(AppSettingsFile.Defaults);
        File.ReadAllText(bak).ShouldBe(json);
        store.LoadSettings().SchemaVersion.ShouldBe(2);
    }

    [Fact]
    public void Malformed_is_moved_to_bad()
    {
        File.WriteAllText(P, "{ not json");
        new StateStore(_dir).LoadSettings().ShouldBe(AppSettingsFile.Defaults);
        File.Exists(P + ".bad").ShouldBeTrue();
    }

    [Fact]
    public void Oversize_is_moved_to_bad()
    {
        File.WriteAllText(P, "{\"schemaVersion\":2,\"skin\":\"" + new string('a', 70 * 1024) + "\"}");
        new StateStore(_dir).LoadSettings().ShouldBe(AppSettingsFile.Defaults);
        File.Exists(P + ".bad").ShouldBeTrue();
    }

    [Theory]
    [InlineData("{\"confirmQuit\":false}")]
    [InlineData("{\"schemaVersion\":-3}")]
    public void Missing_or_negative_schema_is_moved_to_bad(string json)
    {
        File.WriteAllText(P, json);
        new StateStore(_dir).LoadSettings().ShouldBe(AppSettingsFile.Defaults);
        File.Exists(P + ".bad").ShouldBeTrue();
    }

    [Fact]
    public void Out_of_range_values_load_clamped_without_rename_or_rewrite()
    {
        const string json = "{\"schemaVersion\":2,\"petScale\":999,\"sound\":{\"enabled\":true,\"volume\":-5}}";
        File.WriteAllText(P, json);
        var s = new StateStore(_dir).LoadSettings();
        s.PetScale.ShouldBe(150);
        s.Sound!.Volume.ShouldBe(0);
        File.ReadAllText(P).ShouldBe(json);
        File.Exists(P + ".bad").ShouldBeFalse();
    }

    [Fact]
    public void V2_without_autoUpdate_loads_true()
    {
        File.WriteAllText(P, "{\"schemaVersion\":2,\"petScale\":120}");
        var s = new StateStore(_dir).LoadSettings();
        s.AutoUpdate.ShouldBeTrue();
        s.SchemaVersion.ShouldBe(2);
    }

    [Fact]
    public void V2_with_autoUpdate_false_keeps_false_through_save_and_reload()
    {
        File.WriteAllText(P, "{\"schemaVersion\":2,\"autoUpdate\":false}");
        var store = new StateStore(_dir);
        var s = store.LoadSettings();
        s.AutoUpdate.ShouldBeFalse();
        store.SaveSettings(s);
        new StateStore(_dir).LoadSettings().AutoUpdate.ShouldBeFalse();
    }
}

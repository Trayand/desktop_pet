using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-ss-" + Guid.NewGuid().ToString("N"));
    private string P => Path.Combine(_dir, "settings.json");

    public SettingsStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    [Fact]
    public void Save_normalises_and_stamps_schema()
    {
        var store = new StateStore(_dir);
        store.SaveSettings(AppSettingsFile.Defaults with { SchemaVersion = 1, PetScale = 999 });
        var s = store.LoadSettings();
        s.PetScale.ShouldBe(200);
        s.SchemaVersion.ShouldBe(2);
        File.ReadAllText(P).ShouldContain("\"petScale\": 200");
    }

    [Fact]
    public void Save_leaves_no_tmp()
    {
        new StateStore(_dir).SaveSettings(AppSettingsFile.Defaults);
        File.Exists(P + ".tmp").ShouldBeFalse();
    }

    [Fact]
    public void EnsureFilesExist_writes_v2_defaults()
    {
        var store = new StateStore(_dir);
        store.EnsureFilesExist();
        File.Exists(Path.Combine(_dir, "state.json")).ShouldBeTrue();
        store.LoadSettings().ShouldBe(AppSettingsFile.Defaults);
    }

    [Fact]
    public void Every_field_round_trips()
    {
        var f = new AppSettingsFile(2, false, true, 150, "chaotic", false, false, new SoundSettings(true, 80), "calico", "Ctrl+Alt+P", true, new PrankSettings());
        var store = new StateStore(_dir);
        store.SaveSettings(f);
        store.LoadSettings().ShouldBe(f);
    }

    [Fact]
    public void Null_hotkey_round_trips_as_off()
    {
        var store = new StateStore(_dir);
        store.SaveSettings(AppSettingsFile.Defaults with { PanicHotkey = null });
        store.LoadSettings().PanicHotkey.ShouldBeNull();
    }

    [Fact]
    public void Prank_flags_load_false_without_ack_and_acks_round_trip()
    {
        // Owner decision 2026-12-11: the verified constants are true, so a flag survives a load only with its own ack.
        var store = new StateStore(_dir);
        store.SaveSettings(AppSettingsFile.Defaults with { Pranks = new PrankSettings(true, true, true) });
        store.LoadSettings().Pranks.ShouldBe(new PrankSettings(false, false, false));
        store.SaveSettings(AppSettingsFile.Defaults with { Pranks = new PrankSettings(true, true, true, true, true, true) });
        store.LoadSettings().Pranks.ShouldBe(new PrankSettings(true, true, true, true, true, true));
        store.SaveSettings(AppSettingsFile.Defaults with { Pranks = new PrankSettings(true, true, true, CursorAck: true) });
        store.LoadSettings().Pranks.ShouldBe(new PrankSettings(false, true, false, false, true, false));
    }
}

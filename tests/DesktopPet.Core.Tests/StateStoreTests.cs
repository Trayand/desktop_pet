using Xunit;
using DesktopPet.Core.Persistence;
using Shouldly;

namespace DesktopPet.Core.Tests;

public sealed class StateStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-" + Guid.NewGuid().ToString("N"));

    public StateStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private static readonly DateTimeOffset Now = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
    private static PetStateFile Defaults => NeedsMigration.Upgrade(new PetStateFile(1, null, null), Now);

    private string StatePath => Path.Combine(_dir, "state.json");

    [Fact]
    public void Settings_without_confirmQuit_loads_as_true_and_is_not_quarantined()
    {
        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{ \"schemaVersion\": 1 }");
        var s = new StateStore(_dir).LoadSettings();
        s.ConfirmQuit.ShouldBeTrue();
        s.SchemaVersion.ShouldBe(2);
        File.Exists(Path.Combine(_dir, "settings.json.bad")).ShouldBeFalse();
    }

    [Fact]
    public void Settings_confirmQuit_false_round_trips()
    {
        var store = new StateStore(_dir);
        store.SaveSettings(new AppSettingsFile(1, false));
        File.ReadAllText(Path.Combine(_dir, "settings.json")).ShouldContain("\"confirmQuit\": false");
        store.LoadSettings().ConfirmQuit.ShouldBeFalse();
    }

    [Fact]
    public void EnsureFilesExist_creates_settings_schema_1_and_state_schema_2()
    {
        new StateStore(_dir).EnsureFilesExist();
        File.ReadAllText(Path.Combine(_dir, "settings.json")).ShouldContain("\"schemaVersion\": 2");
        File.ReadAllText(StatePath).ShouldContain("\"schemaVersion\": 2");
    }

    [Fact]
    public void EnsureFilesExist_creates_missing_directory()
    {
        var nested = Path.Combine(_dir, "a", "b");
        new StateStore(nested).EnsureFilesExist();
        File.Exists(Path.Combine(nested, "state.json")).ShouldBeTrue();
    }

    [Fact]
    public void EnsureFilesExist_throws_io_or_permission_error_when_root_cannot_be_created()
    {
        var blocker = Path.Combine(_dir, "blocker");
        File.WriteAllText(blocker, "x");
        var store = new StateStore(Path.Combine(blocker, "sub"));
        Should.Throw<Exception>(() => store.EnsureFilesExist())
            .ShouldSatisfyAllConditions(e => (e is IOException or UnauthorizedAccessException).ShouldBeTrue());
    }

    [Fact]
    public void Save_load_round_trips_negatives()
    {
        var s = new StateStore(_dir);
        s.SaveState(new PetStateFile(1, -1500, 42));
        var l = s.LoadState();
        l.PetX.ShouldBe(-1500);
        l.PetY.ShouldBe(42);
    }

    [Fact]
    public void Save_leaves_no_tmp()
    {
        var s = new StateStore(_dir);
        s.SaveState(new PetStateFile(1, 1, 2));
        s.SaveSettings(new AppSettingsFile(1));
        Directory.GetFiles(_dir, "*.tmp").ShouldBeEmpty();
    }

    [Fact]
    public void Invalid_json_renamed_to_bad()
    {
        File.WriteAllText(StatePath, "{ not json");
        var l = new StateStore(_dir, () => Now).LoadState();
        l.ShouldBe(Defaults);
        File.Exists(StatePath + ".bad").ShouldBeTrue();
        File.Exists(StatePath).ShouldBeFalse();
    }

    [Fact]
    public void Oversize_file_is_corrupt()
    {
        File.WriteAllText(StatePath, new string(' ', (int)StateStore.MaxFileBytes + 10) + "{\"schemaVersion\":1,\"petX\":5,\"petY\":5}");
        var l = new StateStore(_dir).LoadState();
        l.PetX.ShouldBeNull();
        File.Exists(StatePath + ".bad").ShouldBeTrue();
    }

    [Fact]
    public void Wrong_schema_gives_defaults()
    {
        File.WriteAllText(StatePath, "{\"schemaVersion\":3,\"petX\":5,\"petY\":5}");
        new StateStore(_dir, () => Now).LoadState().ShouldBe(Defaults);
    }

    [Fact]
    public void Absurd_coordinates_are_discarded()
    {
        File.WriteAllText(StatePath, "{\"schemaVersion\":1,\"petX\":100001,\"petY\":-999999}");
        var l = new StateStore(_dir).LoadState();
        l.PetX.ShouldBeNull();
        l.PetY.ShouldBeNull();
    }

    [Fact]
    public void Missing_file_gives_defaults_without_bad()
    {
        new StateStore(_dir, () => Now).LoadState().ShouldBe(Defaults);
        File.Exists(StatePath + ".bad").ShouldBeFalse();
    }

    [Fact]
    public void Corrupt_settings_recovered()
    {
        var p = Path.Combine(_dir, "settings.json");
        File.WriteAllText(p, "garbage");
        new StateStore(_dir).LoadSettings().ShouldBe(AppSettingsFile.Defaults);
        File.Exists(p + ".bad").ShouldBeTrue();
    }
}

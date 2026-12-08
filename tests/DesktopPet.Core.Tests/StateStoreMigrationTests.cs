using Xunit;
using DesktopPet.Core.Persistence;
using Shouldly;

namespace DesktopPet.Core.Tests;

public sealed class StateStoreMigrationTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-" + Guid.NewGuid().ToString("N"));

    public StateStoreMigrationTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private string StatePath => Path.Combine(_dir, "state.json");
    private StateStore Store() => new(_dir, () => Now);

    // ---- pure functions ----

    [Fact]
    public void Upgrade_keeps_position_and_defaults_needs()
    {
        var u = NeedsMigration.Upgrade(new PetStateFile(1, 120, 340), Now);
        u.SchemaVersion.ShouldBe(2);
        u.PetX.ShouldBe(120);
        u.PetY.ShouldBe(340);
        u.Hunger.ShouldBe(70);
        u.Energy.ShouldBe(70);
        u.Happiness.ShouldBe(70);
        u.NeedsSavedUtc.ShouldBe(Now.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
        u.HouseX.ShouldBeNull();
        u.HouseY.ShouldBeNull();
        u.BowlX.ShouldBeNull();
        u.BowlY.ShouldBeNull();
        u.BowlHasFood.ShouldBeFalse();
        u.BowlFoodPlacedUtc.ShouldBeNull();
    }

    [Fact]
    public void Sanitize_clamps_needs()
    {
        var s = NeedsMigration.Sanitize(new PetStateFile(2, 1, 1, Hunger: 250, Energy: -5, Happiness: 40), Now);
        s.Hunger.ShouldBe(100);
        s.Energy.ShouldBe(0);
        s.Happiness.ShouldBe(40);
    }

    [Fact]
    public void Sanitize_non_finite_needs_become_default()
    {
        var s = NeedsMigration.Sanitize(
            new PetStateFile(2, 1, 1, Hunger: double.NaN, Energy: double.PositiveInfinity, Happiness: double.NegativeInfinity), Now);
        s.Hunger.ShouldBe(70);
        s.Energy.ShouldBe(70);
        s.Happiness.ShouldBe(70);
    }

    [Fact]
    public void Sanitize_nulls_out_of_range_coordinates_and_keeps_negatives()
    {
        var s = NeedsMigration.Sanitize(new PetStateFile(2, 200000, -1500, HouseX: 200000, BowlY: 200000, HouseY: -1500), Now);
        s.PetX.ShouldBeNull();
        s.PetY.ShouldBe(-1500);
        s.HouseX.ShouldBeNull();
        s.BowlY.ShouldBeNull();
        s.HouseY.ShouldBe(-1500);
    }

    [Theory]
    [InlineData("2019-12-31T00:00:00Z")]
    [InlineData("not a date")]
    [InlineData("2026-11-03T00:00:00Z")]
    public void Sanitize_nulls_bad_timestamps(string value)
    {
        var s = NeedsMigration.Sanitize(new PetStateFile(2, 1, 1, NeedsSavedUtc: value), Now);
        s.NeedsSavedUtc.ShouldBeNull();
    }

    [Fact]
    public void Sanitize_keeps_valid_timestamp()
    {
        var s = NeedsMigration.Sanitize(new PetStateFile(2, 1, 1, NeedsSavedUtc: "2026-10-01T10:00:00Z"), Now);
        s.NeedsSavedUtc.ShouldBe("2026-10-01T10:00:00Z");
    }

    [Fact]
    public void Sanitize_bowl_food_requires_valid_placed_time()
    {
        NeedsMigration.Sanitize(new PetStateFile(2, 1, 1, BowlHasFood: true, BowlFoodPlacedUtc: "garbage"), Now)
            .ShouldSatisfyAllConditions(
                x => x.BowlFoodPlacedUtc.ShouldBeNull(),
                x => x.BowlHasFood.ShouldBeFalse());
        NeedsMigration.Sanitize(new PetStateFile(2, 1, 1, BowlHasFood: true), Now).BowlHasFood.ShouldBeFalse();
        NeedsMigration.Sanitize(new PetStateFile(2, 1, 1, BowlHasFood: true, BowlFoodPlacedUtc: "2026-10-31T00:00:00Z"), Now)
            .BowlHasFood.ShouldBeTrue();
    }

    // ---- store level ----

    [Fact]
    public void V1_file_loads_with_position_is_untouched_and_not_quarantined()
    {
        const string v1 = "{\"schemaVersion\":1,\"petX\":120,\"petY\":340}";
        File.WriteAllText(StatePath, v1);

        var l = Store().LoadState();

        l.SchemaVersion.ShouldBe(2);
        l.PetX.ShouldBe(120);
        l.PetY.ShouldBe(340);
        l.Hunger.ShouldBe(70);
        l.Energy.ShouldBe(70);
        l.Happiness.ShouldBe(70);
        l.HouseX.ShouldBeNull();
        l.BowlX.ShouldBeNull();
        File.Exists(StatePath + ".bad").ShouldBeFalse();
        File.Exists(StatePath).ShouldBeTrue();
        File.ReadAllText(StatePath).ShouldBe(v1);
    }

    [Fact]
    public void Save_writes_schema_2_even_for_a_v1_record_and_round_trips_everything()
    {
        var store = Store();
        var saved = new PetStateFile(1, 10, 20, 30, 40, 50, "2026-10-31T00:00:00Z", 100, 200, 300, 400, true, "2026-10-31T01:00:00Z");
        store.SaveState(saved);
        File.ReadAllText(StatePath).ShouldContain("\"schemaVersion\": 2");
        store.LoadState().ShouldBe(saved with { SchemaVersion = 2 });
    }

    [Fact]
    public void V1_save_after_load_produces_v2_file()
    {
        File.WriteAllText(StatePath, "{\"schemaVersion\":1,\"petX\":120,\"petY\":340}");
        var store = Store();
        store.SaveState(store.LoadState());
        File.ReadAllText(StatePath).ShouldContain("\"schemaVersion\": 2");
        store.LoadState().PetX.ShouldBe(120);
    }

    [Fact]
    public void V2_file_without_update_fields_loads_them_as_null_and_is_not_quarantined()
    {
        File.WriteAllText(StatePath, "{\"schemaVersion\":2,\"petX\":7,\"petY\":8,\"hunger\":50}");
        var l = Store().LoadState();
        l.SchemaVersion.ShouldBe(2);
        l.PetX.ShouldBe(7);
        l.SkippedUpdateVersion.ShouldBeNull();
        l.LastNotifiedVersion.ShouldBeNull();
        File.Exists(StatePath + ".bad").ShouldBeFalse();
    }

    [Fact]
    public void Skipped_and_notified_versions_round_trip()
    {
        var store = Store();
        var saved = new PetStateFile(2, 1, 2, SkippedUpdateVersion: "0.1.1", LastNotifiedVersion: "0.1.1");
        store.SaveState(saved);
        File.ReadAllText(StatePath).ShouldContain("\"skippedUpdateVersion\"");
        var l = store.LoadState();
        l.SkippedUpdateVersion.ShouldBe("0.1.1");
        l.LastNotifiedVersion.ShouldBe("0.1.1");
    }

    [Fact]
    public void Schema_3_malformed_and_oversize_go_to_bad_with_v2_defaults()
    {
        var expected = NeedsMigration.Upgrade(new PetStateFile(1, null, null), Now);

        File.WriteAllText(StatePath, "{\"schemaVersion\":3,\"petX\":5,\"petY\":5}");
        Store().LoadState().ShouldBe(expected);
        File.Exists(StatePath + ".bad").ShouldBeTrue();
        File.Delete(StatePath + ".bad");

        File.WriteAllText(StatePath, "{ nope");
        Store().LoadState().ShouldBe(expected);
        File.Exists(StatePath + ".bad").ShouldBeTrue();
        File.Delete(StatePath + ".bad");

        File.WriteAllText(StatePath, new string(' ', (int)StateStore.MaxFileBytes + 10) + "{\"schemaVersion\":2}");
        Store().LoadState().ShouldBe(expected);
        File.Exists(StatePath + ".bad").ShouldBeTrue();
    }

    [Fact]
    public void Settings_accept_schema_1_only()
    {
        var p = Path.Combine(_dir, "settings.json");
        File.WriteAllText(p, "{\"schemaVersion\":1}");
        Store().LoadSettings().SchemaVersion.ShouldBe(2); // D-22: v1 upgrades in memory
        File.Exists(p + ".bad").ShouldBeFalse();

        File.WriteAllText(p, "{\"schemaVersion\":0}");
        Store().LoadSettings().SchemaVersion.ShouldBe(2);
        File.Exists(p + ".bad").ShouldBeTrue();
    }

    [Fact]
    public void EnsureFilesExist_creates_v2_state_using_clock()
    {
        Store().EnsureFilesExist();
        var text = File.ReadAllText(StatePath);
        text.ShouldContain("\"schemaVersion\": 2");
        Store().LoadState().NeedsSavedUtc.ShouldBe(Now.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Absurd_values_in_v2_file_are_sanitized_on_load()
    {
        File.WriteAllText(StatePath,
            "{\"schemaVersion\":2,\"petX\":1,\"petY\":2,\"hunger\":999,\"houseX\":999999,\"needsSavedUtc\":\"1999-01-01T00:00:00Z\"}");
        var l = Store().LoadState();
        l.Hunger.ShouldBe(100);
        l.HouseX.ShouldBeNull();
        l.NeedsSavedUtc.ShouldBeNull();
        File.Exists(StatePath + ".bad").ShouldBeFalse();
    }
}

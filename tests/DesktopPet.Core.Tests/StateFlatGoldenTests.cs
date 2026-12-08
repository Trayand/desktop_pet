using System.Text.Json;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 11 D-15/D-23 golden: the flat v2 state.json record (pet 0) is byte-stable, and saving state with the default
/// store creates no pets.json.
/// </summary>
public class StateFlatGoldenTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    private static string Norm(string s) => s.Replace("\r\n", "\n").TrimEnd('\n');

    private static PetStateFile Fixed() => new(
        SchemaVersion: 2, PetX: 120, PetY: 340,
        Hunger: 61.5, Energy: 72.25, Happiness: 83.75,
        NeedsSavedUtc: "2026-12-06T10:00:00.0000000+00:00",
        HouseX: 1500, HouseY: 1040, BowlX: 1700, BowlY: 1040,
        BowlHasFood: true, BowlFoodPlacedUtc: "2026-12-06T09:45:00.0000000+00:00",
        SkippedUpdateVersion: "1.2.3", LastNotifiedVersion: "1.2.4");

    [Fact]
    public void Flat_state_record_matches_the_committed_golden()
    {
        var path = Path.Combine(FindRepoRoot(), "tests", "DesktopPet.Core.Tests", "golden", "state-flat-v2.json");
        var actual = JsonSerializer.Serialize(Fixed(), DesktopPetJsonContext.Default.PetStateFile);
        Norm(actual).ShouldBe(Norm(File.ReadAllText(path)));
    }

    [Fact]
    public void SaveState_writes_state_json_and_no_pets_json()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dp-p11-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new StateStore(dir);
            store.SaveState(Fixed());
            File.Exists(Path.Combine(dir, "state.json")).ShouldBeTrue();
            File.Exists(Path.Combine(dir, "pets.json")).ShouldBeFalse();
            Directory.EnumerateFiles(dir, "pets*").ShouldBeEmpty();
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}

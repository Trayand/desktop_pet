using DesktopPet.Core.Logging;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class RosterStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-" + Guid.NewGuid().ToString("N"));
    public RosterStoreTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private string P => Path.Combine(_dir, "pets.json");

    private static List<PetRecord> Two() => new()
    {
        new(1, "Alpha", "cat", 10, 20, 50, 60, 70, "2026-12-01T00:00:00.0000000Z"),
        new(2, "Beta", "dog"),
    };

    [Fact]
    public void Load_without_file_is_absent_and_creates_nothing()
    {
        var l = new RosterStore(_dir).Load();
        l.Status.ShouldBe(RosterLoadStatus.Absent);
        l.Extras.ShouldBeEmpty();
        Directory.GetFileSystemEntries(_dir).ShouldBeEmpty();
    }

    [Fact]
    public void Save_round_trips_and_empty_save_deletes()
    {
        var s = new RosterStore(_dir);
        s.Save(Two(), "Prime");
        var l = s.Load();
        l.Status.ShouldBe(RosterLoadStatus.Ok);
        l.Extras.ShouldBe(Two().Take(PetLimits.MaxPets - 1));
        File.ReadAllText(P).ShouldContain("\"primaryName\": \"Prime\"");
        s.Save(new List<PetRecord>());
        File.Exists(P).ShouldBeFalse();
    }

    [Theory]
    [InlineData("not json {")]
    [InlineData("{ \"schemaVersion\": 0, \"pets\": [] }")]
    [InlineData("OVERSIZE")]
    public void Corrupt_files_are_quarantined_with_a_count_only_log(string content)
    {
        if (content == "OVERSIZE")
            content = "{ \"schemaVersion\": 1, \"pets\": [ {\"id\":1,\"name\":\"SecretName\"} ], \"pad\": \"" + new string('x', 70_000) + "\" }";
        else content = content.Replace("[]", "[ {\"id\":1,\"name\":\"SecretName\"} ]");
        File.WriteAllText(P, content);
        var logDir = Path.Combine(_dir, "logs");
        var l = new RosterStore(_dir, new LocalLog(logDir)).Load();
        l.Status.ShouldBe(RosterLoadStatus.Quarantined);
        l.Extras.ShouldBeEmpty();
        File.Exists(P).ShouldBeFalse();
        File.Exists(P + ".bad").ShouldBeTrue();
        var log = File.ReadAllText(Path.Combine(logDir, LocalLog.FileName));
        log.ShouldNotContain("SecretName");
    }

    private const string Future = "{ \"schemaVersion\": 2, \"pets\": [ {\"id\":1,\"name\":\"Zed\"} ], \"newField\": true }";

    [Fact]
    public void Future_schema_is_untouched_on_load_and_backed_up_once_before_save()
    {
        File.WriteAllText(P, Future);
        var s = new RosterStore(_dir);
        var l = s.Load();
        l.Status.ShouldBe(RosterLoadStatus.FutureSchema);
        l.Extras.ShouldBeEmpty();
        File.ReadAllText(P).ShouldBe(Future);
        File.Exists(P + ".bad").ShouldBeFalse();
        s.Save(Two());
        File.ReadAllText(P + ".v2.bak").ShouldBe(Future);
        s.Load().Status.ShouldBe(RosterLoadStatus.Ok);
        s.Save(Two());
        File.ReadAllText(P + ".v2.bak").ShouldBe(Future);
    }

    [Fact]
    public void Save_empty_never_deletes_a_future_schema_file()
    {
        File.WriteAllText(P, Future);
        var s = new RosterStore(_dir);
        s.Load().Status.ShouldBe(RosterLoadStatus.FutureSchema);
        s.Save(new List<PetRecord>());
        File.ReadAllText(P).ShouldBe(Future);
        File.Exists(P + ".v2.bak").ShouldBeFalse();
        new RosterStore(_dir).Save(new List<PetRecord>());
        File.ReadAllText(P).ShouldBe(Future);
    }

    [Fact]
    public void Save_empty_with_schema_1_deletes_and_with_no_file_creates_nothing()
    {
        var s = new RosterStore(_dir);
        s.Save(new List<PetRecord>());
        Directory.GetFileSystemEntries(_dir).ShouldBeEmpty();
        File.WriteAllText(P, "{ \"schemaVersion\": 1, \"pets\": [] }");
        s.Save(new List<PetRecord>());
        File.Exists(P).ShouldBeFalse();
    }

    [Fact]
    public void Save_leaves_no_tmp_and_never_touches_state_json()
    {
        var state = Path.Combine(_dir, "state.json");
        new RosterStore(_dir).Save(Two());
        File.Exists(P + ".tmp").ShouldBeFalse();
        File.Exists(state).ShouldBeFalse();
        File.WriteAllText(state, "sentinel");
        var s = new RosterStore(_dir);
        s.Load(); s.Save(Two()); s.Save(new List<PetRecord>());
        File.ReadAllText(state).ShouldBe("sentinel");
    }

    [Fact]
    public void Many_extras_load_at_most_MaxPets_minus_one()
    {
        var recs = Enumerable.Range(1, 1000).Select(i => "{\"id\":" + i + "}");
        File.WriteAllText(P, "{\"schemaVersion\":1,\"pets\":[" + string.Join(",", recs) + "]}");
        new FileInfo(P).Length.ShouldBeLessThan(StateStore.MaxFileBytes);
        new RosterStore(_dir).Load().Extras.Count.ShouldBe(PetLimits.MaxPets - 1);
    }
}

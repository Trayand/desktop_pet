using System.Text.Json;

namespace DesktopPet.Core.Persistence;

public enum RosterLoadStatus { Absent, Ok, Quarantined, FutureSchema }

public sealed record RosterLoad(IReadOnlyList<PetRecord> Extras, RosterLoadStatus Status, string? PrimaryName = null);

/// <summary>
/// pets.json load and save (D-15, D-23, D-40). Extras only; state.json is never read or written here. Log lines carry
/// counts only, never names or positions. Write ordering against state.json is the caller's job (plan 11-11).
/// </summary>
public sealed class RosterStore
{
    private readonly string _root;
    private readonly Logging.LocalLog? _log;
    private int _futureVersion;

    public RosterStore(string root, Logging.LocalLog? log = null)
    {
        _root = root;
        _log = log;
    }

    private string PetsPath => Path.Combine(_root, "pets.json");

    public RosterLoad Load()
    {
        _futureVersion = 0;
        if (!File.Exists(PetsPath)) return new RosterLoad(Array.Empty<PetRecord>(), RosterLoadStatus.Absent);
        // Accept every schema >= 1 so a newer file is not quarantined; schema 0, junk and oversize are.
        var file = StateStore.Load(PetsPath, DesktopPetJsonContext.Default.PetsFile, f => f.SchemaVersion, v => v >= 1);
        if (file is null)
        {
            _log?.Write("WARN", "pets.json unreadable; quarantined, running with the primary pet only");
            return new RosterLoad(Array.Empty<PetRecord>(), RosterLoadStatus.Quarantined);
        }
        if (file.SchemaVersion > PetsFile.CurrentSchema)
        {
            _futureVersion = file.SchemaVersion;
            _log?.Write("WARN", "pets.json has newer schema " + file.SchemaVersion + "; running with the primary pet only");
            return new RosterLoad(Array.Empty<PetRecord>(), RosterLoadStatus.FutureSchema);
        }
        var extras = new List<PetRecord>();
        if (file.Pets is not null)
            foreach (var r in file.Pets)
            {
                if (extras.Count >= PetLimits.MaxPets - 1) break;
                if (r is not null) extras.Add(r);
            }
        if (file.Pets is { } all && all.Count > extras.Count)
            _log?.Write("WARN", "pets.json listed " + all.Count + " pets; kept " + extras.Count);
        return new RosterLoad(extras, RosterLoadStatus.Ok, file.PrimaryName);
    }

    /// <summary>Writes pets.json for extras or a renamed pet 0; with neither, deletes it only when it is absent or schema 1 (D-40).</summary>
    public void Save(IReadOnlyList<PetRecord> extras, string? primaryName = null) =>
        Save(extras.Count == 0 && primaryName is null ? null : new PetsFile(PetsFile.CurrentSchema, new List<PetRecord>(extras), primaryName));

    /// <summary>Saves the roster file from PetRoster.ToFile(); null means delete (subject to D-40).</summary>
    public void Save(PetsFile? file)
    {
        if (file is null || (file.Pets.Count == 0 && file.PrimaryName is null))
        {
            DeleteIfOwnSchema();
            return;
        }
        if (_futureVersion > 0) BackupFuture();
        StateStore.Save(PetsPath, file with { SchemaVersion = PetsFile.CurrentSchema }, DesktopPetJsonContext.Default.PetsFile);
    }

    private void BackupFuture()
    {
        try
        {
            var bak = PetsPath + ".v" + _futureVersion + ".bak";
            if (File.Exists(PetsPath) && !File.Exists(bak)) File.Copy(PetsPath, bak);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Write("WARN", "pets.json backup copy failed");
        }
        _futureVersion = 0;
    }

    private void DeleteIfOwnSchema()
    {
        try
        {
            var fi = new FileInfo(PetsPath);
            if (!fi.Exists) return;
            if (fi.Length > StateStore.MaxFileBytes) return; // unreadable: never delete
            var file = JsonSerializer.Deserialize(File.ReadAllText(PetsPath), DesktopPetJsonContext.Default.PetsFile);
            if (file is null || file.SchemaVersion != PetsFile.CurrentSchema) return;
            File.Delete(PetsPath);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // Unreadable or locked: leave the file alone.
        }
    }
}

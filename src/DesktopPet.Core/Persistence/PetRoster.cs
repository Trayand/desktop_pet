using System.Globalization;

namespace DesktopPet.Core.Persistence;

/// <summary>
/// Pure roster of pets (D-01, D-05, D-06, D-08, D-15, D-16). Index 0 of Entries is the primary pet (Id 0); extras
/// are the records persisted in pets.json. No disk, no Win32, and FromFile never throws on hostile input.
/// </summary>
public sealed class PetRoster
{
    private readonly List<PetRecord> _extras = new();
    private string _primaryName;
    private string _primarySkin;

    public PetRoster(string primaryName, string primarySkin, IEnumerable<PetRecord>? extras = null)
    {
        _primaryName = PetNames.Sanitize(primaryName, 1);
        _primarySkin = primarySkin ?? "";
        if (extras is null) return;
        foreach (var e in extras)
        {
            if (_extras.Count >= PetLimits.MaxPets - 1) break;
            if (e is null || e.Id <= 0 || _extras.Exists(x => x.Id == e.Id)) continue;
            _extras.Add(e);
        }
    }

    public string PrimaryName => _primaryName;
    public string PrimarySkin => _primarySkin;

    /// <summary>Total pets including the primary.</summary>
    public int Count => 1 + _extras.Count;

    public bool CanAdd => Count < PetLimits.MaxPets;


    public IReadOnlyList<PetRecord> Extras => _extras;

    public IReadOnlyList<PetRecord> Entries
    {
        get
        {
            var list = new List<PetRecord>(Count) { new(0, _primaryName, _primarySkin) };
            list.AddRange(_extras);
            return list;
        }
    }

    public bool TryAdd(string defaultSkin, out PetRecord added)
    {
        added = null!;
        if (!CanAdd) return false;
        int id = 1;
        while (_extras.Exists(x => x.Id == id)) id++;
        // 0.3.1: a cat added beside a cat stays a cat when pet 0 later changes skin.
        added = new PetRecord(id, PetNames.Default(id + 1), string.IsNullOrEmpty(defaultSkin) ? Settings.BuiltInSkins.Cat : defaultSkin);
        _extras.Add(added);
        return true;
    }

    /// <summary>D-08: id 0 (the primary) is never removable.</summary>
    public bool Remove(int id)
    {
        if (id == 0) return false;
        return _extras.RemoveAll(x => x.Id == id) > 0;
    }

    public bool Rename(int id, string name)
    {
        if (id == 0)
        {
            _primaryName = PetNames.Sanitize(name, 1);
            return true;
        }
        int i = _extras.FindIndex(x => x.Id == id);
        if (i < 0) return false;
        _extras[i] = _extras[i] with { Name = PetNames.Sanitize(name, id + 1) };
        return true;
    }

    public bool SetSkin(int id, string skin)
    {
        if (!Settings.SkinNames.IsPetSkin(skin)) return false;
        if (id == 0) { _primarySkin = skin; return true; }
        int i = _extras.FindIndex(x => x.Id == id);
        if (i < 0) return false;
        _extras[i] = _extras[i] with { Skin = skin };
        return true;
    }

    /// <summary>Pet 0's name when it is not the default, else null.</summary>
    public string? CustomPrimaryName => _primaryName == PetNames.Default(1) ? null : _primaryName;

    /// <summary>Null when only the primary exists under its default name (D-15), so no pets.json is written for those users.</summary>
    public PetsFile? ToFile() =>
        _extras.Count == 0 && CustomPrimaryName is null ? null : new PetsFile(PetsFile.CurrentSchema, new List<PetRecord>(_extras), _primaryName);

    public static PetRoster FromFile(PetsFile? file, string primaryName, string primarySkin, Func<string, bool> skinResolves)
    {
        var clean = new List<PetRecord>();
        var seen = new HashSet<int>();
        var records = file?.Pets;
        if (records is not null)
        {
            foreach (var r in records)
            {
                if (clean.Count >= PetLimits.MaxPets - 1) break;
                if (r is null || r.Id <= 0 || !seen.Add(r.Id)) continue;
                clean.Add(Clean(r, primarySkin, skinResolves));
            }
        }
        var name = primaryName;
        if (!string.IsNullOrWhiteSpace(file?.PrimaryName)) name = file!.PrimaryName!;
        return new PetRoster(name, primarySkin, clean);
    }

    private static PetRecord Clean(PetRecord r, string primarySkin, Func<string, bool> skinResolves)
    {
        string skin = r.Skin is not null && Settings.SkinNames.IsPetSkin(r.Skin) && Resolves(skinResolves, r.Skin)
            ? r.Skin : primarySkin;
        string? saved = null;
        if (r.NeedsSavedUtc is { Length: <= 64 } t
            && DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _))
            saved = t;
        return new PetRecord(r.Id, PetNames.Sanitize(r.Name, r.Id + 1), skin,
            NeedsMigration.InRange(r.X), NeedsMigration.InRange(r.Y),
            Need(r.Hunger), Need(r.Energy), Need(r.Happiness), saved);
    }

    private static bool Resolves(Func<string, bool> f, string name)
    {
        try { return f is not null && f(name); }
        catch (Exception) { return false; }
    }

    private static double? Need(double? v) =>
        v is null ? null : double.IsFinite(v.Value) ? Math.Clamp(v.Value, 0, 100) : NeedsMigration.DefaultNeed;
}

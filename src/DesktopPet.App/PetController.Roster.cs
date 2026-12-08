using System.Globalization;
using DesktopPet.Core;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>One row of the pet list (plan 11-11, consumed by the settings UI in plan 11-12). Id 0 is the primary pet.</summary>
public sealed record PetListItem(int Id, string Name, string SkinName, bool IsPrimary);

/// <summary>
/// Phase 11 plan 11 (D-01, D-05, D-06, D-08, D-15, D-16, D-23, D-26, D-29): the roster. Load and save pets.json, add, remove,
/// rename and re-skin pets with the MaxPets cap and the frame-memory split. Nothing here adds a pet by itself (D-15), nothing
/// subscribes a world broadcast event (D-39), and no log line carries a pet name or a position.
/// This file holds none of the D-32 count-pinned tokens.
/// </summary>
public sealed partial class PetController
{
    private readonly RosterStore _rosterStore = new(AppPaths.DataRoot, LocalLog.Default);
    private PetRoster _roster = new(PetNames.Default(1), "");
    private bool _rosterDirty;
    private bool _restOnly;

    /// <summary>Raised on the UI thread after every successful roster change (add, remove, rename, skin).</summary>
    public event Action? PetsChanged;

    /// <summary>The roster size limit (D-01).</summary>
    public int MaxPets => PetLimits.MaxPets;

    public bool CanAddPet => !_disposed && _pets.Count < PetLimits.MaxPets;

    public IReadOnlyList<PetListItem> Pets
    {
        get
        {
            var list = new List<PetListItem>(_pets.Count);
            foreach (var rec in _roster.Entries)
            {
                if (FindPet(rec.Id) is null) continue;
                var skin = rec.Id == 0 ? PrimarySkinName() : rec.Skin ?? "";
                list.Add(new PetListItem(rec.Id, rec.Name ?? PetNames.Default(rec.Id + 1), skin, rec.Id == 0));
            }
            return list;
        }
    }

    private PetInstance? FindPet(int id)
    {
        foreach (var p in _pets)
            if (p.Id == id) return p;
        return null;
    }

    /// <summary>Pet 0's skin folder name (the settings Skin); empty means the built-in pet. Pet 0's skin is the default for new pets (D-05).</summary>
    private string PrimarySkinName() => Primary._pack.IsBuiltIn ? "" : _settings?.Skin ?? "";

    private static string BuiltinPackDir => Path.Combine(AppContext.BaseDirectory, "assets", "builtin-pack");

    private static string SkinsRoot => Path.Combine(AppPaths.DataRoot, "skins");

    /// <summary>T-11-11-02: the allowlist and containment of SkinNames.TryResolve decide; any failure returns null.</summary>
    private static LoadedPack? LoadPackFor(string? skin)
    {
        try
        {
            string? dir = null;
            if (!string.IsNullOrEmpty(skin) && !SkinNames.TryResolve(SkinsRoot, skin, out dir)) return null;
            var r = PackLoader.Load(BuiltinPackDir, dir);
            return r.RejectedPackName is null ? r.Pack : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool SkinResolves(string skin) =>
        SkinNames.TryResolve(SkinsRoot, skin, out var dir) && Directory.Exists(dir);

    // ---------------------------------------------------------------- startup

    /// <summary>
    /// D-15, D-23, D-40: loads pets.json once and creates one pet per saved extra. A missing, corrupt or future-schema file means
    /// pet 0 alone and nothing is written. Extras are never subscribed to world broadcast events (D-39).
    /// </summary>
    private void LoadRosterAtStartup()
    {
        var load = _rosterStore.Load();
        PetsFile? file = load.Status == RosterLoadStatus.Ok
            ? new PetsFile(PetsFile.CurrentSchema, new List<PetRecord>(load.Extras), load.PrimaryName)
            : null;
        _roster = PetRoster.FromFile(file, PetNames.Default(1), PrimarySkinName(), SkinResolves);
        foreach (var rec in new List<PetRecord>(_roster.Extras))
        {
            PetInstance? pet = null;
            try { pet = BuildExtra(rec, fresh: false); }
            catch (Exception ex) { LocalLog.Default.Write("WARN", "saved pet could not be created", ex); }
            if (pet is null) { _roster.Remove(rec.Id); continue; }
            _pets.Add(pet);
            pet.BindLoop(_merge.CreateSlot());
        }
        if (_pets.Count > 1) ApplyFrameBudget();
        if (_roster.Extras.Count > 0) LocalLog.Default.Write("INFO", "roster loaded; pets " + _pets.Count.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Two-phase construction (D-20): Create, then AttachWindow with the roster id (above 0, so it registers no notifications).
    /// A fresh pet gets default needs and no copied state (D-29); a saved one gets its saved needs, offline decay and spot.
    /// Returns null when the window could not be created (AttachWindow already released what it made).
    /// </summary>
    private PetInstance? BuildExtra(PetRecord rec, bool fresh)
    {
        var pack = LoadPackFor(rec.Skin) ?? Primary._pack; // D-05: an unresolvable skin falls back to pet 0's
        var now = DateTimeOffset.UtcNow;
        NeedsTracker needs;
        var welcome = false;
        double rcx, rfeet, scale = Primary._scale;
        int size = Primary._size;
        if (fresh)
        {
            needs = NeedsTracker.Restore(Needs.Initial, null, now, out _, out _, timeScale: _needsTimeScale);
            rcx = Primary._sim.Cx + Primary._size * 0.9 * (_pets.Count); // beside pet 0 on the floor; NearestValidPlacement fixes the rest
            rfeet = Primary._sim.FeetY;
        }
        else
        {
            var saved = new Needs(rec.Hunger ?? Needs.Initial.Hunger, rec.Energy ?? Needs.Initial.Energy,
                rec.Happiness ?? Needs.Initial.Happiness);
            DateTimeOffset? savedUtc = DateTimeOffset.TryParse(rec.NeedsSavedUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var parsed) ? parsed : null;
            needs = NeedsTracker.Restore(saved, savedUtc, now, out _, out welcome, timeScale: _needsTimeScale);
            PxPoint? at = rec is { X: { } x, Y: { } y } ? new PxPoint(x, y) : null;
            var (cx, feet, anchor) = MonitorLayoutMath.RestoreFeetCentre(_monitors, at);
            rcx = cx;
            rfeet = feet;
            if (at is not null && anchor is not null) { scale = ScaleFor(anchor.Dpi); size = SizeFor(anchor.Dpi); }
            else if (at is null) { rcx = Primary._sim.Cx + Primary._size * 0.9 * rec.Id; rfeet = Primary._sim.FeetY; }
        }
        if (!_bubblesOn) welcome = false;
        AttachSharedBowl(needs); // D-24: every pet's tracker reads the one bowl portion
        var pet = PetInstance.Create(this, pack, needs, welcome, _world, rcx, rfeet, scale, size, _restOnly,
            runTick: Tick, reactionNow: ReactionNow, updateIconPlay: static _ => { }); // 11-11b: the one icon-play director belongs to pet 0 only
        pet._lastNeedsSaveStamp = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            pet.AttachWindow(rec.Id);
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("ERROR", "extra pet window failed", ex);
            return null;
        }
        return pet;
    }

    // ---------------------------------------------------------------- add and remove

    /// <summary>D-01: refuses at MaxPets. The new pet is presented by the normal Show path on the next tick (D-36).</summary>
    public bool TryAddPet(out int id)
    {
        id = -1;
        if (_disposed || _pets.Count >= PetLimits.MaxPets) return false;
        if (!_roster.TryAdd(PrimarySkinName(), out var rec)) return false;
        PetInstance? pet = null;
        try { pet = BuildExtra(rec, fresh: true); }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "add pet failed", ex); }
        if (pet is null)
        {
            _roster.Remove(rec.Id);
            return false;
        }
        _pets.Add(pet);
        pet.BindLoop(_merge.CreateSlot());
        pet._paused = Primary._paused; // 11-11b: a pet added during a user pause starts paused
        ApplyConcealToNewPet(pet); // D-25, D-36: a latched panic or user hide starts the new pet hidden; never shows a window
        ApplyFrameBudget();
        ApplyNeedsMode(); // 11-11b: the new pet's tracker takes the current pause/away mode
        _nextInputCheckAt = _proc.Elapsed; // D-29: the new pet's first PollInput runs on the next tick
        if (_settings is { } current) ApplySettings(current); // per-pet live settings (expressive, dodge, chase) reach the new pet
        Guarded("Surface refresh failed", RefreshSurfaces);
        _rosterDirty = true;
        id = rec.Id;
        LocalLog.Default.Write("INFO", "pet added; pets " + _pets.Count.ToString(CultureInfo.InvariantCulture));
        AfterRosterChange();
        return true;
    }

    /// <summary>D-08: pet 0 is never removed. Releases its claims, then its window and cache, then rewrites pets.json.</summary>
    public bool RemovePet(int id)
    {
        if (_disposed || id == 0) return false;
        var pet = FindPet(id);
        if (pet is null || !_roster.Remove(id)) return false;
        ReleaseClaimsFor(id);
        _pets.Remove(pet);
        try { pet.Loop.Release(); } catch (Exception ex) { ReportFailure("Pet loop release failed", ex); }
        try { pet._frames.SetByteBudget(0); } catch { } // the cache has no Dispose; drop its strips now
        try { pet._fx.Dispose(); } catch { }
        try { pet._window.Dispose(); } catch { }
        if (_roster.Extras.Count == 0) _roster = new PetRoster(PetNames.Default(1), PrimarySkinName()); // pet 0's name is the default again
        ApplyFrameBudget();
        _rosterDirty = true;
        LocalLog.Default.Write("INFO", "pet removed; pets " + _pets.Count.ToString(CultureInfo.InvariantCulture));
        AfterRosterChange();
        return true;
    }

    /// <summary>D-26: the shared frame-memory cap is split over the pets on every add and remove.</summary>
    private void ApplyFrameBudget()
    {
        foreach (var p in _pets)
            p._frames.SetByteBudget(FrameBudgetPolicy.PerCacheBytes(_pets.Count));
    }

    private void AfterRosterChange()
    {
        Guarded("Roster save failed", SaveNeedsOnly);
        try { PetsChanged?.Invoke(); }
        catch (Exception ex) { ReportFailure("PetsChanged handler failed", ex); }
        ScheduleAll();
    }

    // ---------------------------------------------------------------- rename and skin

    /// <summary>
    /// D-06, D-16: names are sanitised, duplicates allowed. Pet 0 can be renamed only while extras exist; its name lives only in
    /// PetsFile.PrimaryName (nothing goes to state.json or settings.json).
    /// </summary>
    public bool RenamePet(int id, string name)
    {
        if (_disposed || !_roster.Rename(id, name)) return false;
        _rosterDirty = true;
        AfterRosterChange();
        return true;
    }

    /// <summary>
    /// D-05: pet 0 swaps its pack through the existing pack swap (the host persists the settings Skin, SettingsHost.TrySelectSkin);
    /// any other pet swaps only itself. An unresolvable skin changes nothing and returns false.
    /// </summary>
    public bool TrySetPetSkin(int id, string skinName)
    {
        if (_disposed || !SkinNames.IsValid(skinName)) return false;
        var pet = FindPet(id);
        if (pet is null) return false;
        var pack = LoadPackFor(skinName);
        if (pack is null) return false;
        if (!SwapPackFor(pet, pack, out _)) return false;
        if (id != 0)
        {
            if (!_roster.SetSkin(id, skinName)) return false;
            _rosterDirty = true;
        }
        AfterRosterChange();
        return true;
    }

    // ---------------------------------------------------------------- save (D-23, D-40)

    /// <summary>
    /// Writes pets.json before state.json. Only when the roster is dirty or extras exist; an unchanged single-pet run never
    /// touches the file (so a future-schema or quarantined file survives). Never throws; the dirty flag clears only on success.
    /// </summary>
    private void SaveRosterIfNeeded()
    {
        try
        {
            if (_rosterDirty || _pets.Count > 1)
            {
                _rosterStore.Save(BuildExtraRecords(), _roster.Count > 1 ? _roster.PrimaryName : null);
                _rosterDirty = false;
            }
        }
        catch (Exception)
        {
            LocalLog.Default.Write("WARN", "pets.json could not be saved");
        }
    }

    private List<PetRecord> BuildExtraRecords()
    {
        var now = DateTimeOffset.UtcNow;
        var list = new List<PetRecord>(_roster.Extras.Count);
        foreach (var rec in _roster.Extras)
        {
            var p = FindPet(rec.Id);
            if (p is null) { list.Add(rec); continue; }
            p._needs.Advance(now);
            var n = p._needs.Current;
            var grounded = p._sim.State == MotionState.Grounded;
            list.Add(rec with
            {
                X = grounded ? p.TopLeft.X : rec.X,
                Y = grounded ? p.TopLeft.Y : rec.Y,
                Hunger = n.Hunger,
                Energy = n.Energy,
                Happiness = n.Happiness,
                NeedsSavedUtc = now.ToString("o", CultureInfo.InvariantCulture),
            });
        }
        return list;
    }
}

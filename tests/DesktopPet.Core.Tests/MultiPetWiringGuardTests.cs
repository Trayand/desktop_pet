using System.Text.RegularExpressions;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 11 plan 11 (D-01, D-05, D-15, D-16, D-23, D-26, D-29, D-36, D-40): roster wiring guards over the controller union
/// (PetController*.cs and PetInstance*.cs). New guards only; no existing guard value was edited.
/// </summary>
public class MultiPetWiringGuardTests
{
    private static string AppDir => Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.App");
    private static string Union() => PetSources.Controller(AppDir);
    private static string RosterFile() => File.ReadAllText(Path.Combine(AppDir, "PetController.Roster.cs"));

    private static int Count(string text, string token) => Regex.Matches(text, Regex.Escape(token)).Count;

    private static string Body(string text, string signature)
    {
        var at = text.IndexOf(signature, StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0, signature);
        var open = text.IndexOf('{', at);
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return text.Substring(open, i - open + 1);
        }
        throw new InvalidOperationException("unbalanced " + signature);
    }

    [Fact]
    public void Roster_is_loaded_once_and_nothing_adds_a_pet_automatically()
    {
        Count(Union(), "_rosterStore.Load(").ShouldBe(1);
        var holders = Directory.EnumerateFiles(AppDir, "*.cs", SearchOption.TopDirectoryOnly)
            .Where(f => File.ReadAllText(f).Contains("TryAddPet(", StringComparison.Ordinal))
            .Select(Path.GetFileName).ToList();
        holders.ShouldBeSubsetOf(new[] { "PetController.Roster.cs", "ISettingsHost.cs", "SettingsHost.cs" });
        holders.ShouldContain("PetController.Roster.cs");
        Count(RosterFile(), "TryAddPet(").ShouldBe(1);
        // The startup path creates extras only from the loaded roster and never calls TryAddPet.
        Body(RosterFile(), "private void LoadRosterAtStartup()").ShouldNotContain("TryAddPet(");
    }

    [Fact]
    public void Roster_save_precedes_the_state_save_in_the_single_save_method()
    {
        var body = Body(File.ReadAllText(Path.Combine(AppDir, "PetController.cs")), "private bool TryWriteState(PxPoint pos)");
        var roster = body.IndexOf("SaveRosterIfNeeded()", StringComparison.Ordinal);
        var state = body.IndexOf("_store.SaveState(", StringComparison.Ordinal);
        roster.ShouldBeGreaterThanOrEqualTo(0);
        state.ShouldBeGreaterThan(roster);
        Count(Union(), "_store.SaveState(").ShouldBe(1);
    }

    [Fact]
    public void RemovePet_refuses_pet_zero_releases_claims_and_disposes_the_instance()
    {
        var body = Body(RosterFile(), "public bool RemovePet(int id)");
        body.ShouldContain("id == 0");
        var release = body.IndexOf("ReleaseClaimsFor(id)", StringComparison.Ordinal);
        release.ShouldBeGreaterThanOrEqualTo(0);
        body.IndexOf("pet._window.Dispose()", StringComparison.Ordinal).ShouldBeGreaterThan(release);
        body.ShouldContain("pet._fx.Dispose()");
        body.ShouldContain("pet.Loop.Release()");
        body.ShouldContain("ApplyFrameBudget()");
    }

    [Fact]
    public void TryAddPet_checks_the_cap_conceals_budgets_and_uses_two_phase_construction()
    {
        var body = Body(RosterFile(), "public bool TryAddPet(out int id)");
        body.ShouldContain("PetLimits.MaxPets");
        body.ShouldContain("ApplyConcealToNewPet(");
        body.ShouldContain("ApplyFrameBudget()");
        body.ShouldContain("_nextInputCheckAt = _proc.Elapsed;");
        var build = Body(RosterFile(), "private PetInstance? BuildExtra(");
        var create = build.IndexOf("PetInstance.Create(", StringComparison.Ordinal);
        var attach = build.IndexOf("AttachWindow(rec.Id)", StringComparison.Ordinal);
        create.ShouldBeGreaterThanOrEqualTo(0);
        attach.ShouldBeGreaterThan(create);
        RosterFile().ShouldNotContain("WorldEventRaised");
        RosterFile().ShouldNotContain("SessionCodeObserved");
        Count(File.ReadAllText(Path.Combine(AppDir, "PetInstance.cs")), "registerNotifications: index == 0").ShouldBe(1);
    }

    [Fact]
    public void Log_lines_in_the_roster_file_never_carry_a_pet_name()
    {
        var lines = RosterFile().Split('\n').Where(l => l.Contains("LocalLog.Default.Write(", StringComparison.Ordinal)).ToList();
        lines.Count.ShouldBeGreaterThan(0);
        foreach (var l in lines)
        {
            l.ShouldNotContain(".Name", Case.Sensitive, l);
            l.ShouldNotContain("rec.", Case.Sensitive, l);
        }
    }

    [Fact]
    public void Roster_file_is_written_only_when_dirty_or_extras_exist_and_never_deleted_by_the_controller()
    {
        var u = Union();
        Count(u, "_rosterStore.Save(").ShouldBe(1);
        var at = u.IndexOf("_rosterStore.Save(", StringComparison.Ordinal);
        var cond = u.LastIndexOf("if (", at, StringComparison.Ordinal);
        var condition = u.Substring(cond, at - cond);
        condition.ShouldContain("_rosterDirty");
        condition.ShouldContain("_pets.Count > 1");
        u.ShouldNotContain("File.Delete");
        u.ShouldNotContain("File.Move");
        u.ShouldNotContain("pets.json\"");
        // The startup path never saves: LoadRosterAtStartup has no Save call.
        Body(RosterFile(), "private void LoadRosterAtStartup()").ShouldNotContain(".Save(");
        // The dirty flag is cleared after the save, set by every roster change.
        var save = Body(RosterFile(), "private void SaveRosterIfNeeded()");
        save.IndexOf("_rosterStore.Save(", StringComparison.Ordinal)
            .ShouldBeLessThan(save.IndexOf("_rosterDirty = false;", StringComparison.Ordinal));
        foreach (var m in new[] { "public bool TryAddPet(out int id)", "public bool RemovePet(int id)", "public bool RenamePet(int id, string name)", "public bool TrySetPetSkin(int id, string skinName)" })
            Body(RosterFile(), m).ShouldContain("_rosterDirty = true;");
    }

    [Fact]
    public void Roster_file_adds_no_hidden_exit_and_no_window_show()
    {
        var f = RosterFile();
        f.ShouldNotContain("ExitHidden(");
        f.ShouldNotContain("SetVisible(true)");
        f.ShouldNotContain("_loop.Schedule(");
        f.ShouldNotContain("Environment.GetEnvironmentVariable");
        var u = Union();
        Count(u, "ExitHidden(\"").ShouldBe(2);
        Count(u, "_window.SetVisible(true)").ShouldBe(2);
    }

    [Fact]
    public void Frame_budget_is_split_over_every_cache_on_every_add_and_remove()
    {
        var f = RosterFile();
        Body(f, "private void ApplyFrameBudget()").ShouldContain("SetByteBudget(FrameBudgetPolicy.PerCacheBytes(_pets.Count))");
        Body(f, "public bool TryAddPet(out int id)").ShouldContain("ApplyFrameBudget()");
        Body(f, "public bool RemovePet(int id)").ShouldContain("ApplyFrameBudget()");
        Body(f, "private void LoadRosterAtStartup()").ShouldContain("ApplyFrameBudget()");
    }

    [Fact]
    public void Pet_names_are_written_only_to_the_roster_never_to_state_or_settings()
    {
        foreach (var t in new[] { typeof(PetStateFile), typeof(AppSettingsFile) })
            t.GetProperties().Select(p => p.Name).ShouldNotContain(n => n.Contains("PetName") || n.Contains("PrimaryName"), t.Name);
        var f = RosterFile();
        f.ShouldNotContain("PetStateFile");
        f.ShouldNotContain("AppSettingsFile");
        f.ShouldNotContain("SaveSettings");
        // Rename goes only through the roster (D-16 refusal for pet 0 lives in PetRoster).
        Body(f, "public bool RenamePet(int id, string name)").ShouldContain("_roster.Rename(id, name)");
    }

    [Fact]
    public void Skin_swap_for_a_pet_goes_through_the_one_pack_swap()
    {
        var f = RosterFile();
        var body = Body(f, "public bool TrySetPetSkin(int id, string skinName)");
        body.ShouldContain("SwapPackFor(pet, pack, out _)");
        body.ShouldContain("LoadPackFor(skinName)");
        var ctl = File.ReadAllText(Path.Combine(AppDir, "PetController.cs"));
        ctl.ShouldContain("public bool TrySwapPack(LoadedPack pack, out string? error) => SwapPackFor(Primary, pack, out error);");
        Count(Union(), "new FrameCache(").ShouldBe(2); // pinned by Phase11BaselineTests; the swap is shared, not copied
        Body(f, "private PetInstance? BuildExtra(").ShouldContain("?? Primary._pack");
    }

    // ---- behaviour of the pure roster rules the controller relies on

    [Fact]
    public void Pet_zero_rename_works_alone_and_the_name_goes_only_to_PrimaryName()
    {
        var r = new PetRoster(PetNames.Default(1), "");
        r.ToFile().ShouldBeNull();
        r.Rename(0, "Boss").ShouldBeTrue();
        r.ToFile()!.PrimaryName.ShouldBe("Boss");
        r.ToFile()!.Pets.ShouldBeEmpty();
        r.TryAdd("", out var added).ShouldBeTrue();
        r.Rename(0, "Boss").ShouldBeTrue();
        var file = r.ToFile()!;
        file.PrimaryName.ShouldBe("Boss");
        file.Pets.Count.ShouldBe(1);
        file.Pets[0].Id.ShouldBe(added.Id);
        r.Remove(0).ShouldBeFalse();
    }

    [Fact]
    public void Primary_name_round_trips_through_RosterStore_and_the_last_removal_deletes_the_file()
    {
        var dir = Directory.CreateTempSubdirectory("pets11").FullName;
        try
        {
            var store = new RosterStore(dir);
            store.Load().Status.ShouldBe(RosterLoadStatus.Absent);
            File.Exists(Path.Combine(dir, "pets.json")).ShouldBeFalse();
            store.Save(new List<PetRecord> { new(1, "Two", "") }, "Boss");
            var load = new RosterStore(dir).Load();
            load.Status.ShouldBe(RosterLoadStatus.Ok);
            load.PrimaryName.ShouldBe("Boss");
            var roster = PetRoster.FromFile(new PetsFile(1, new List<PetRecord>(load.Extras), load.PrimaryName), "Pet 1", "", _ => true);
            roster.PrimaryName.ShouldBe("Boss");
            store.Save(new List<PetRecord>(), null);
            File.Exists(Path.Combine(dir, "pets.json")).ShouldBeFalse();
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_roster_loaded_with_too_many_pets_is_truncated_without_a_crash()
    {
        var many = Enumerable.Range(1, PetLimits.HardCeiling + 5).Select(i => new PetRecord(i, "n" + i, "")).ToList();
        var r = PetRoster.FromFile(new PetsFile(1, many), "Pet 1", "", _ => true);
        r.Count.ShouldBe(PetLimits.MaxPets);
        r.CanAdd.ShouldBeFalse();
        r.TryAdd("", out _).ShouldBeFalse();
    }
}

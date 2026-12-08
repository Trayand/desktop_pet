using System.Text.RegularExpressions;
using DesktopPet.Core.Multi;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 11 plan 12 (D-01, D-06, D-07, D-09, D-15, D-16): the Pets section wiring. New guards only; token presence over
/// the settings window, host and tray sources.
/// </summary>
public class PetsSettingsUiGuardTests
{
    private static string AppDir => Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.App");
    private static string App(string name) => File.ReadAllText(Path.Combine(AppDir, name));

    [Fact]
    public void Pets_section_is_a_collapsed_expander_and_the_tray_is_unchanged()
    {
        var a = App("SettingsWindow.axaml");
        Regex.IsMatch(a, "<Expander x:Name=\"PetsSection\"[^>]*Header=\"Pets\"[^>]*IsExpanded=\"False\"").ShouldBeTrue();
        foreach (var f in new[] { "WindowsTrayHost.cs", "ITrayHost.cs" })
            App(f).ShouldNotContain("AddPet");
    }

    [Fact]
    public void Host_interface_declares_the_members_and_the_host_implements_them_through_the_coordinator()
    {
        var i = App("ISettingsHost.cs");
        foreach (var m in new[] { "Pets {", "MaxPets {", "CanAddPet {", "AddPet(out", "RemovePet(", "RenamePet(", "TrySetPetSkin(", "PetsChanged" })
            i.ShouldContain(m);
        var h = App("SettingsHost.cs");
        h.ShouldContain("_pet()");
        h.ShouldContain("PetNames.Sanitize(name, id + 1)");
        h.ShouldContain("pet.RenamePet(id, PetNames.Sanitize(name, id + 1))"); // sanitised as the argument, before the coordinator sees it
        // Pet 0 goes through the settings-persisting skin path; extras through the coordinator.
        h.ShouldContain("if (id == 0) return TrySelectSkin(");
        h.ShouldContain("pet.TrySetPetSkin(id, folderName)");
    }

    [Fact]
    public void TryAddPet_is_called_only_by_the_host_and_the_window_adds_only_from_the_button_handler()
    {
        var holders = Directory.EnumerateFiles(AppDir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) &&
                        !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .Where(f => File.ReadAllText(f).Contains("TryAddPet(", StringComparison.Ordinal))
            .Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToList();
        // Allowed holders are PetController.Roster.cs, ISettingsHost.cs, SettingsHost.cs (the interface now declares AddPet).
        holders.ShouldBe(new[] { "PetController.Roster.cs", "SettingsHost.cs" });
        // The window reaches the host's AddPet only through the Add button handler.
        var w = App("SettingsWindow.axaml.cs");
        w.ShouldNotContain("TryAddPet");
        Regex.Matches(w, @"_host\.AddPet\(").Count.ShouldBe(1);
        var at = w.IndexOf("private void OnAddPetClick()", StringComparison.Ordinal);
        at.ShouldBeGreaterThan(0);
        w.IndexOf("_host.AddPet(", StringComparison.Ordinal).ShouldBeGreaterThan(at);
        w.ShouldContain("_addPet.Click += (_, _) => OnAddPetClick();");
    }

    [Fact]
    public void Copy_comes_from_the_model_and_names_are_capped_at_24()
    {
        PetsPanelModel.FirstPetStays.ShouldBe("The first pet stays");
        PetsPanelModel.RenameFirstHint.ShouldBe("Add a second pet to rename the first");
        PetsPanelModel.ConfirmPrompt.ShouldBe("Remove?");
        PetsPanelModel.ConfirmYes.ShouldBe("Yes, remove");
        PetsPanelModel.ConfirmCancel.ShouldBe("Cancel");
        PetLimits.MaxNameLength.ShouldBe(24);
        var w = App("SettingsWindow.axaml.cs");
        w.ShouldContain("MaxLength = PetLimits.MaxNameLength");
        foreach (var token in new[] { "PetsPanelModel.RemoveHint(", "PetsPanelModel.RenameHint(", "PetsPanelModel.ConfirmYes", "PetsPanelModel.SectionVisible(", "PetsPanelModel.RemoveEnabled(", "PetsPanelModel.RenameEnabled(" })
            w.ShouldContain(token);
        // The window holds no rule literals of its own.
        w.ShouldNotContain("The first pet stays");
        w.ShouldNotContain("Add a second pet to rename the first");
    }

    [Fact]
    public void Settings_schema_is_unchanged_and_holds_no_pet_roster_field()
    {
        AppSettingsFile.CurrentSchema.ShouldBe(2);
        var f = File.ReadAllText(Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.Core", "Persistence", "AppSettingsFile.cs"));
        f.ShouldNotContain("Roster");
        f.ShouldNotContain("PetNames");
        Regex.IsMatch(f, @"\bPets\b").ShouldBeFalse();
        Regex.IsMatch(f, @"\bMaxPets\b").ShouldBeFalse();
    }

    [Fact]
    public void Window_does_not_reference_the_controller_and_reset_does_not_remove_pets()
    {
        var w = App("SettingsWindow.axaml.cs");
        w.ShouldNotContain("PetController");
        var at = w.IndexOf("private void OnResetClick()", StringComparison.Ordinal);
        var end = w.IndexOf("\n    }", at, StringComparison.Ordinal);
        w.Substring(at, end - at).ShouldNotContain("RemovePet");
        // The section is hidden by the model flag and the host supplies MaxPets.
        w.ShouldContain("_petsSection.IsVisible = visible;");
        w.ShouldContain("_host.MaxPets");
    }
}

using DesktopPet.Core.Persistence;

namespace DesktopPet.Core.Multi;

/// <summary>
/// Pure rules for the Settings "Pets" section (plan 11-12; D-01, D-07, D-08, D-16). Plain data in and out; the window holds no
/// rules of its own. The copy lives here as constants so the UI guard can pin it.
/// </summary>
public static class PetsPanelModel
{
    public const string SectionTitle = "Pets";
    public const string FirstPetStays = "The first pet stays";
    public const string RenameFirstHint = "Add a second pet to rename the first";
    public const string ExtraKeepsSkinHint = "Added pets cannot switch back to the built-in cat.";
    /// <summary>Skin list label of the default pet (the empty skin). The hamster, dog, gecko and goose are listed as "Hamster (built-in)" etc.</summary>
    public const string BuiltInCatLabel = "Cat (built-in)";
    public const string ConfirmPrompt = "Remove?";
    public const string ConfirmYes = "Yes, remove";
    public const string ConfirmCancel = "Cancel";

    /// <summary>The whole section is hidden when only one pet is allowed (D-01).</summary>
    public static bool SectionVisible(int maxPets) => maxPets >= 2;

    public static bool CanAdd(int petCount, int maxPets) => petCount < maxPets;

    /// <summary>Hint shown when Add is disabled at the cap; empty otherwise.</summary>
    public static string AddHint(int petCount, int maxPets) =>
        CanAdd(petCount, maxPets) ? "" : "Up to " + maxPets.ToString(System.Globalization.CultureInfo.InvariantCulture) + " pets";

    /// <summary>Pet 0 is never removed (D-08).</summary>
    public static bool RemoveEnabled(int id) => id != 0;

    public static string RemoveHint(int id) => id == 0 ? FirstPetStays : "";

    /// <summary>D-16: pet 0 can be renamed only while an extra pet exists.</summary>
    public static bool RenameEnabled(int id, int petCount) => id != 0 || petCount >= 2;

    public static string RenameHint(int id, int petCount) => RenameEnabled(id, petCount) ? "" : RenameFirstHint;

    /// <summary>D-06: the same sanitising the host applies; empty input gives "Pet N" where N is id + 1.</summary>
    public static string NormalizeName(string? raw, int id) => PetNames.Sanitize(raw, id + 1);

    /// <summary>
    /// Extras cannot go back to the built-in pet (it is stored as an empty skin). A skin option is selectable for pet 0 always,
    /// and for an extra only when it is an installed skin or it is the extra's current choice.
    /// </summary>
    public static bool SkinOptionEnabled(int id, string? optionFolder, string? currentFolder) =>
        id == 0 || !string.IsNullOrEmpty(optionFolder) || string.IsNullOrEmpty(currentFolder);

    public static bool ShowExtraSkinHint(int id) => id != 0;
}

public enum PetRowState { Idle, Confirm }

/// <summary>Inline two-step removal (D-07): Remove, then "Yes, remove" or "Cancel". One row is in Confirm at a time.</summary>
public sealed class RemoveConfirmation
{
    private int? _pending;

    public PetRowState StateOf(int id) => _pending == id ? PetRowState.Confirm : PetRowState.Idle;

    /// <summary>First Remove press moves the row to Confirm and cancels any other row. Pet 0 never enters Confirm.</summary>
    public void Press(int id)
    {
        if (!PetsPanelModel.RemoveEnabled(id)) return;
        _pending = id;
    }

    public void Cancel() => _pending = null;

    /// <summary>Returns the id to remove when a row is in Confirm, then returns to Idle; null when nothing was pending.</summary>
    public int? Confirm(int id)
    {
        if (_pending != id) return null;
        _pending = null;
        return id;
    }
}

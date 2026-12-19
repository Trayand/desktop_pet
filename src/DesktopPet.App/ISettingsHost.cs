using DesktopPet.Core;
using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

public readonly record struct AutostartUiState(bool Available, bool Enabled, string? DisabledReason, bool DisabledInTaskManager);

/// <summary>Everything the settings window needs from the App (implemented in 06-22). Keeps the window free of PetController.</summary>
public interface ISettingsHost
{
    SettingsSession Session { get; }
    string SkinsFolder { get; }
    string? SkinSelectionLockedReason { get; }
    IReadOnlyList<SkinEntry> ListSkins();
    /// <summary>The small picture for a pet in the pickers (ADR 0021); null or the built-in cat name is the cat. Null = none.</summary>
    FrameBuffer? SkinPicture(string? folderName);
    bool TrySelectSkin(string? folderName, out string? error);
    void OpenSkinsFolder();
    string PanicStatusText { get; }
    void BeginHotkeyCapture();
    void EndHotkeyCapture();
    HotkeyRegisterResult TrySetPanicHotkey(HotkeyCombo combo, out string? message);
    bool PetConcealed { get; }
    void ShowPet();
    AutostartUiState GetAutostartState();
    bool TrySetAutostart(bool enabled, out string? error);
    /// <summary>Live status line under a prank toggle (D-10).</summary>
    string PrankStatus(PrankKind kind);
    /// <summary>True only when the kind is implemented and verified; otherwise the toggle stays disabled.</summary>
    bool PrankToggleAvailable(PrankKind kind);
    /// <summary>The panic hotkey text for the consent copy, or null.</summary>
    string? PanicComboText { get; }
    /// <summary>The fixed DataRoot\logs folder (D-06). Never a parameter or a setting.</summary>
    string LogsFolder { get; }
    void OpenLogsFolder();
    /// <summary>0.4.1: why sounds are silent right now, or that they are on.</summary>
    string SoundStatusText { get; }
    /// <summary>0.4.1: plays one test tone and returns the line to show.</summary>
    string TestSound();
    /// <summary>True when an update control is wired (installed build); false in a dev run.</summary>
    bool AutoUpdateAvailable { get; }
    string UpdateStatusText { get; }
    bool CanCheckNow { get; }
    void CheckNow();
    /// <summary>0.4.4: an update is downloaded and waiting for a restart.</summary>
    bool UpdateReady { get; }
    /// <summary>0.4.4: quits, installs the staged update and starts the app again (same path as the tray item).</summary>
    void RestartToUpdate();
    event Action? UpdateStatusChanged;

    /// <summary>The roster rows (id 0 is the first pet). Empty when the pet is not running. Plan 11-12.</summary>
    IReadOnlyList<PetListItem> Pets { get; }
    /// <summary>The roster size limit; never a setting (D-01).</summary>
    int MaxPets { get; }
    bool CanAddPet { get; }
    /// <summary>Wraps the coordinator TryAddPet; only the Add button path calls this (D-15). Named AddPet so the window holds no TryAddPet call (11-11 guard pins those to three files).</summary>
    bool AddPet(out int id);
    bool RemovePet(int id);
    /// <summary>The host sanitises the name with PetNames before the coordinator sees it (D-06).</summary>
    bool RenamePet(int id, string name);
    /// <summary>Folder name of the skin; null or empty is the built-in pet (only pet 0 can pick it). Pet 0 goes through TrySelectSkin.</summary>
    bool TrySetPetSkin(int id, string? folderName, out string? error);
    /// <summary>Raised on the UI thread after a roster change.</summary>
    event Action? PetsChanged;
}

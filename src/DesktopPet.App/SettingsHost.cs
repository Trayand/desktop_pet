using System.Diagnostics;
using DesktopPet.Core;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Settings;
using DesktopPet.Core.Update;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>
/// Bridges the settings window to the pet, hotkey and autostart (D-02, D-13, D-16, D-24). UI thread only.
/// </summary>
internal sealed class SettingsHost : ISettingsHost
{
    /// <summary>
    /// True only when 06-SPIKE.md has BOTH A1_STATUS: CONFIRMED and A2_STATUS: CONFIRMED.
    /// Flipped in 08-11 (D-15) on 08-PROBE-RESULTS.md UNINSTALL_PROBE: PASS (real uninstall hook, probe key only, HOOK_MS 414)
    /// plus the Phase 1 install log and the Portable zip listing (Update.exe beside current\). A real logon launch of the
    /// Run value and a real Velopack uninstall were NOT performed. The Run value form is current\DesktopPet.exe (D-14).
    /// </summary>
    internal const bool AutostartLayoutVerified = true;

    private const string NotVerifiedReason = "Not verified in this build";

    private readonly Func<PetController?> _pet;
    private readonly Func<HotkeyWindow?> _hotkey;
    private readonly Func<HotkeyCombo, HotkeyRegisterResult> _registerPanic;
    private readonly Func<string> _panicStatus;
    private readonly string _builtinDir;
    private readonly IUpdateControl? _updates;

    /// <summary>Set by App after construction: the same quit-and-restart path as the tray item (ADR 0016).</summary>
    internal Action? RestartToUpdateAction { get; set; }
    private readonly RunKeyAutostart _run = RunKeyAutostart.ForCurrentUser();

    public SettingsHost(SettingsSession session, Func<PetController?> pet, Func<HotkeyWindow?> hotkey,
        Func<HotkeyCombo, HotkeyRegisterResult> registerPanic, Func<string> panicStatus, string builtinDir,
        string? initialSkin, IUpdateControl? updates = null)
    {
        _updates = updates;
        Session = session;
        _pet = pet;
        _hotkey = hotkey;
        _registerPanic = registerPanic;
        _panicStatus = panicStatus;
        _builtinDir = builtinDir;
        ActiveSkin = initialSkin;
    }

    public SettingsSession Session { get; }

    /// <summary>Folder name of the skin currently running; null means the built-in pet.</summary>
    internal string? ActiveSkin { get; private set; }

    public string SkinsFolder => Path.Combine(AppPaths.DataRoot, "skins");

    public string? SkinSelectionLockedReason =>
        string.IsNullOrEmpty(Environment.GetEnvironmentVariable(PackLocation.EnvVar))
            ? null
            : "A development skin folder is set (DESKTOPPET_PACK_DIR).";

    public IReadOnlyList<SkinEntry> ListSkins() => SkinCatalog.EnumerateWithBuiltIns(SkinsFolder);

    public FrameBuffer? SkinPicture(string? folderName)
    {
        if (string.IsNullOrEmpty(folderName) || folderName == BuiltInSkins.Cat) return SkinPictures.First(_builtinDir);
        return SkinNames.TryResolve(SkinsFolder, folderName, out var dir) ? SkinPictures.First(dir) : null;
    }

    public bool TrySelectSkin(string? folderName, out string? error)
    {
        error = null;
        if (SkinSelectionLockedReason is { } locked) { error = locked; return false; }
        var pet = _pet();
        if (pet is null) { error = "The pet is not running."; return false; }

        PackLoadResult result;
        try
        {
            if (folderName is null) result = PackLoader.Load(_builtinDir, null);
            else
            {
                if (!SkinNames.TryResolve(SkinsFolder, folderName, out var dir)) { error = "That skin name is not valid."; return false; }
                result = PackLoader.Load(_builtinDir, dir);
            }
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("WARN", "skin load failed", ex);
            error = "The skin could not be loaded.";
            return false;
        }
        if (result.RejectedPackName is not null || result.Pack is null)
        {
            error = result.Problems.Count > 0 ? result.Problems[0].ToString() : "The skin is not valid.";
            return false;
        }
        if (!pet.TrySwapPack(result.Pack, out var swapError)) { error = swapError ?? "The skin could not be applied."; return false; }

        ActiveSkin = folderName;
        if (!Session.TryUpdate(s => s with { Skin = folderName }, out _))
            error = "Skin switched, but the choice could not be saved.";
        return true;
    }

    /// <summary>Called by the Changed diff after it swapped the skin itself.</summary>
    internal void SetActiveSkin(string? folder) => ActiveSkin = folder;

    public void OpenSkinsFolder()
    {
        try
        {
            var folder = SkinsFolder;
            Directory.CreateDirectory(folder);
            var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
            psi.ArgumentList.Add(folder);
            using var _ = Process.Start(psi);
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("WARN", "open skins folder failed", ex);
        }
    }

    public string PanicStatusText => _panicStatus();

    public void BeginHotkeyCapture() => _hotkey()?.Suspend();

    public void EndHotkeyCapture() => _hotkey()?.Resume();

    public HotkeyRegisterResult TrySetPanicHotkey(HotkeyCombo combo, out string? message)
    {
        message = null;
        var hk = _hotkey();
        if (hk is null) { message = _panicStatus(); return HotkeyRegisterResult.Error; }
        // The old combo must be live again before the new one is attempted (D-02).
        hk.Resume();
        if (hk.Active is { } active && active.Equals(combo)) return HotkeyRegisterResult.Ok;
        var result = _registerPanic(combo);
        if (result != HotkeyRegisterResult.Ok) message = _panicStatus();
        return result;
    }

    public string PrankStatus(PrankKind kind) =>
        _pet()?.PrankStatusText(kind) ?? PrankStatusLine.Describe(kind, default);

    public bool PrankToggleAvailable(PrankKind kind) => PrankToggleFlow.IsToggleEnabled(kind);

    public string? PanicComboText => Session.Current.PanicHotkey;

    public bool PetConcealed => _pet()?.IsConcealed ?? false;

    public void ShowPet() => _pet()?.ShowPet();

    public string LogsFolder => Path.Combine(AppPaths.DataRoot, "logs");

    public void OpenLogsFolder()
    {
        try
        {
            _pet()?.LogSkippedSounds(closing: false); // so the log being opened has the counts so far
            var folder = LogsFolder;
            Directory.CreateDirectory(folder);
            var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
            psi.ArgumentList.Add(folder);
            using var _ = Process.Start(psi);
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("WARN", "open logs folder failed", ex);
        }
    }

    public bool AutoUpdateAvailable => _updates is not null;

    public string UpdateStatusText => _updates?.StatusText ?? UpdateCopy.StatusLine(UpdateStatus.Disabled, null, "");

    public bool CanCheckNow => _updates?.CanCheckNow ?? false;

    public void CheckNow() => _updates?.RequestCheckNow();

    public bool UpdateReady => _updates?.Status == UpdateStatus.Staged;

    public void RestartToUpdate()
    {
        if (UpdateReady) RestartToUpdateAction?.Invoke();
    }

    public event Action? UpdateStatusChanged
    {
        add { if (_updates is not null) _updates.Changed += value; }
        remove { if (_updates is not null) _updates.Changed -= value; }
    }

    // ---- Pets section (plan 11-12). The coordinator API of PetController.Roster.cs is used as is.

    public string SoundStatusText => _pet()?.SoundStatusText() ?? "";

    public string TestSound() => _pet()?.TestSound() ?? "";

    public IReadOnlyList<PetListItem> Pets => _pet()?.Pets ?? Array.Empty<PetListItem>();

    public int MaxPets => _pet()?.MaxPets ?? PetLimits.MaxPets;

    public bool CanAddPet => _pet()?.CanAddPet ?? false;

    public bool AddPet(out int id)
    {
        id = -1;
        return _pet() is { } pet && pet.TryAddPet(out id);
    }

    public bool RemovePet(int id) => id != 0 && _pet() is { } pet && pet.RemovePet(id);

    public bool RenamePet(int id, string name) =>
        _pet() is { } pet && pet.RenamePet(id, PetNames.Sanitize(name, id + 1));

    public bool TrySetPetSkin(int id, string? folderName, out string? error)
    {
        error = null;
        if (id == 0) return TrySelectSkin(string.IsNullOrEmpty(folderName) ? null : folderName, out error);
        if (string.IsNullOrEmpty(folderName)) { error = "Added pets cannot switch back to the built-in cat."; return false; }
        if (SkinSelectionLockedReason is { } locked) { error = locked; return false; }
        if (_pet() is not { } pet) { error = "The pet is not running."; return false; }
        if (!pet.TrySetPetSkin(id, folderName)) { error = "That skin pack cannot be used."; return false; }
        return true;
    }

    public event Action? PetsChanged
    {
        add { if (_pet() is { } pet) pet.PetsChanged += value; }
        remove { if (_pet() is { } pet) pet.PetsChanged -= value; }
    }

    private bool ResolveRunExe(out string path) => AutostartCommand.TryResolveCurrentExe(
        AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        File.Exists, out path);

    private bool LayoutAvailable(out string path) => ResolveRunExe(out path) && AutostartLayoutVerified;

    public AutostartUiState GetAutostartState()
    {
        var hasExe = ResolveRunExe(out _);
        var available = hasExe && AutostartLayoutVerified;
        string? reason = available ? null
            : !hasExe ? AutostartCommand.DisabledReasonDev
            : NotVerifiedReason;
        if (!AutostartLayoutVerified && hasExe) reason = NotVerifiedReason;
        var present = false;
        var disabledInTm = false;
        try
        {
            present = _run.IsPresent();
            disabledInTm = present && _run.IsDisabledInTaskManager();
        }
        catch (Exception ex) { LocalLog.Default.Write("WARN", "autostart read failed", ex); }
        return new AutostartUiState(available, Session.Current.StartWithWindows && present, reason, disabledInTm);
    }

    public bool TrySetAutostart(bool enabled, out string? error)
    {
        error = null;
        const string Fail = "Could not change the startup entry.";
        try
        {
            if (enabled)
            {
                if (!LayoutAvailable(out var path)) { error = Fail; return false; }
                _run.Set(AutostartCommand.BuildCurrentExe(path));
            }
            else _run.Remove();
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("WARN", "autostart change failed", ex);
            error = Fail;
            return false;
        }
        if (!Session.TryUpdate(s => s with { StartWithWindows = enabled }, out _))
        {
            // Keep registry and setting consistent: undo the registry change.
            try { if (enabled) _run.Remove(); }
            catch (Exception ex) { LocalLog.Default.Write("WARN", "autostart rollback failed", ex); }
            error = Fail;
            return false;
        }
        return true;
    }

    /// <summary>Pitfall 10: re-add the Run value only when the user wants it, it is missing, and Task Manager has not disabled it. Never removes.</summary>
    internal void ReconcileAutostartAtStartup()
    {
        if (!Session.Current.StartWithWindows) return;
        if (!LayoutAvailable(out var path)) return;
        try
        {
            if (_run.IsPresent() || _run.IsDisabledInTaskManager()) return;
            _run.Set(AutostartCommand.BuildCurrentExe(path));
        }
        catch (Exception ex) { LocalLog.Default.Write("WARN", "autostart reconcile failed", ex); }
    }

    /// <summary>Removes the Run value when present (settings reset turning autostart off).</summary>
    internal void RemoveAutostartIfPresent()
    {
        try { if (_run.IsPresent()) _run.Remove(); }
        catch (Exception ex) { LocalLog.Default.Write("WARN", "autostart remove failed", ex); }
    }
}

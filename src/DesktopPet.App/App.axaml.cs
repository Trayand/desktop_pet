using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using DesktopPet.Core;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Settings;
using DesktopPet.Core.Update;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

public sealed class App : Application
{
    private sealed record PendingNotice(string Title, string Text);

    private PendingNotice? _pendingNotice;
    private bool _trayAdded;
    private PetController? _pet;
    private IDisposable? _noticeSub;
    private StateStore _store = null!;
    private SettingsSession _session = null!;
    internal HotkeyWindow? _hotkey;
    internal string _panicStatus = "Panic hotkey is off";
    private ITrayHost? _tray;
    private QuitDialog? _quitDialog;
    private DispatcherTimer? _trayRetry;
    private SettingsHost? _settingsHost;
    private UpdateService? _updates;
    private bool _updatesStarted;
    private SettingsWindow? _settingsWindow;
    private FirstRunWindow? _firstRunWindow;
    private DispatcherTimer? _firstRunTimer;
#if DEBUG
    private DebugOverlayWindow? _overlay;
#endif
    private IClassicDesktopStyleApplicationLifetime? _lifetime;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            _lifetime = lifetime;
            // DEF-1: a UI-thread exception must not kill the process silently. Handled=true keeps it alive; it counts
            // against the shared PetController budget (UI thread only).
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                e.Handled = true;
                if (_pet is not null) _pet.ReportFailure("UI thread unhandled exception", e.Exception);
                else LocalLog.Default.Write("ERROR", "UI thread unhandled exception", e.Exception);
            };
            var builtin = Path.Combine(AppContext.BaseDirectory, "assets", "builtin-pack");
            _store = new StateStore(AppPaths.DataRoot);
            try { _store.EnsureFilesExist(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LocalLog.Default.Write("WARN", "Settings folder not writable", ex);
            }
            _session = new SettingsSession(_store, () => DateTimeOffset.UtcNow);
            PackLoadResult result;
            try
            {
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(PackLocation.EnvVar)))
                {
                    result = PackLoader.Load(builtin);
                }
                else
                {
                    // D-13: the saved skin; settings are never edited at startup.
                    var skinsRoot = Path.Combine(AppPaths.DataRoot, "skins");
                    var resolve = SkinStartup.Resolve(_session.Current.Skin, skinsRoot, null);
                    result = PackLoader.Load(builtin, resolve.UserPackDir);
                    if (resolve.Notice is not null && _pendingNotice is null)
                        _pendingNotice = new PendingNotice("Desktop Pet: pack not loaded", resolve.Notice);
                }
            }
            catch (Exception ex)
            {
                LocalLog.Default.Write("ERROR", "Pack load failed", ex);
                try
                {
                    result = PackLoader.Load(builtin, null);
                    _pendingNotice = new PendingNotice("Desktop Pet: pack not loaded",
                        "The configured pack could not be loaded. Using the built-in pet.");
                }
                catch (Exception ex2)
                {
                    LocalLog.Default.Write("ERROR", "Built-in pack load failed", ex2);
                    ShowArtError();
                    base.OnFrameworkInitializationCompleted();
                    return;
                }
            }

            // D-12: a broken built-in pack has no fallback sprite.
            if (result.Pack is null)
            {
                LocalLog.Default.Write("ERROR", "Built-in pack invalid: "
                    + string.Join("; ", result.Problems.Select(p => p.ToString())));
                ShowArtError();
                base.OnFrameworkInitializationCompleted();
                return;
            }

            // D-10: a rejected user pack falls back to the built-in pet with a log entry and one notification.
            if (result.RejectedPackName is not null)
            {
                LocalLog.Default.Write("WARN", $"Pack '{result.RejectedPackName}' rejected: "
                    + string.Join("; ", result.Problems.Select(p => p.ToString())));
                var first = result.Problems.Count > 0 ? result.Problems[0].ToString() : "invalid pack";
                _pendingNotice = new PendingNotice("Desktop Pet: pack not loaded",
                    $"{result.RejectedPackName}: {first}. Using the built-in pet.");
            }

            try
            {
                _pet = new PetController(result.Pack);
            }
            catch (Exception ex) when (!result.Pack.IsBuiltIn)
            {
                // The user pack passed the validator but failed at construction/preload (e.g. truncated PNG data).
                LocalLog.Default.Write("ERROR", $"Pack '{result.Pack.Name}' failed to load", ex);
                _pendingNotice = new PendingNotice("Desktop Pet: pack not loaded",
                    $"{result.Pack.Name}: {ex.Message}. Using the built-in pet.");
                try
                {
                    var fallback = PackLoader.Load(builtin, null).Pack;
                    if (fallback is null) throw new InvalidDataException("Built-in pack invalid");
                    _pet = new PetController(fallback);
                }
                catch (Exception ex2)
                {
                    LocalLog.Default.Write("ERROR", "Pet art failed to load", ex2);
                    ShowArtError();
                    base.OnFrameworkInitializationCompleted();
                    return;
                }
            }
            catch (Exception ex)
            {
                LocalLog.Default.Write("ERROR", "Pet art failed to load", ex);
                ShowArtError();
                base.OnFrameworkInitializationCompleted();
                return;
            }
            _pet.ApplySettings(_session.Current);
            _pet.FatalFailure += () => Dispatcher.UIThread.Post(() => Quit("fatal"));
            // Subscribe BEFORE StartPranks (raised-before-subscribe guard); notices wait in _pendingNotice until the tray exists.
            _noticeSub = _pet.SubscribePrankNotices(n => Dispatcher.UIThread.Post(() =>
                AppGuard("Prank notice", () => ShowPrankNotice(n))));
            var envPack = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(PackLocation.EnvVar));
            _updates = new UpdateService(() => _session.Current.AutoUpdate, _pet.UpdateState, _pet.PersistUpdateState,
                Program.GetVersion(), (level, msg) => LocalLog.Default.Write(level, msg));
            _updates.Changed += () => Dispatcher.UIThread.Post(() => AppGuard("Update notice", MaybeNotifyUpdate));
            _settingsHost = new SettingsHost(_session, () => _pet, () => _hotkey, RegisterPanic,
                () => _panicStatus, builtin, _pet.PackIsBuiltIn || envPack ? null : _session.Current.Skin, _updates);
            _settingsHost.RestartToUpdateAction = () => { _restartAfterQuit = true; Quit("update"); };
            _session.Changed += (prev, next) => AppGuard("Apply settings", () => ApplySettingsChange(prev, next, builtin));
            _pet.FirstPresented += () => AppGuard("First run", ScheduleFirstRun);
            if (_pet.HasPresented) AppGuard("First run", ScheduleFirstRun); // the first frame is presented in the PetController constructor
            _pet.FirstPresented += () => AppGuard("Updates", StartUpdates); // 2 min delay counts from the first frame (D-19)
            if (_pet.HasPresented) AppGuard("Updates", StartUpdates);
            try
            {
                CreateTray();
                CreateHotkey();
                AppGuard("Autostart reconcile", () => _settingsHost.ReconcileAutostartAtStartup());
                if (_trayAdded) FlushNotice();
                // D-17: the startup replay runs only now, after the subscription and the tray exist.
                AppGuard("Start pranks", () => _pet?.StartPranks());
            }
            catch (Exception ex)
            {
                // WR-03: no tray means no menu and no Quit, so do not leave a pet running that cannot be closed.
                // TODO(DIST-04): route to local log; stderr is discarded in WinExe
                Console.Error.WriteLine(ex);
                StopTrayRetry();
                try { _hotkey?.Dispose(); } catch { }
                _hotkey = null;
                _tray?.Dispose();
                _tray = null;
                _pet?.SavePosition();
                _pet?.Dispose();
                _pet = null;
                ShowError("The notification area is unavailable, so the pet could not be started. Sign in again or restart Explorer, then try again.");
                base.OnFrameworkInitializationCompleted();
                return;
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void CreateTray()
    {
        _tray = new WindowsTrayHost();
        _tray.PauseToggleRequested += () => Dispatcher.UIThread.Post(TogglePause);
        _tray.QuitRequested += () => Dispatcher.UIThread.Post(OnQuitRequested);
        _tray.MenuStateProvider = () => new TrayMenuState(
            Paused: _pet?.IsPaused ?? false,
            Concealed: _pet?.IsConcealed ?? false,
            BowlHasFood: _pet?.BowlHasFood ?? false,
#if DEBUG
            DebugChecked: _overlay is not null,
            IncludeDebug: true,
#else
            DebugChecked: false,
            IncludeDebug: false,
#endif
            LaserOn: _pet?.LaserOn ?? false,
            TreatsFull: _pet?.TreatsFull ?? false,
            SoundOn: _session.Current.Sound?.Enabled ?? false,
            UpdateReady: _updates?.Status == UpdateStatus.Staged);
        _tray.SoundToggleRequested += () => Dispatcher.UIThread.Post(() => AppGuard("Tray sounds", ToggleSound));
        _tray.RestartToUpdateRequested += () => Dispatcher.UIThread.Post(() =>
        {
            _restartAfterQuit = true;
            Quit("update");
        });
        _tray.ToyRequested += c => Dispatcher.UIThread.Post(() => AppGuard("Tray toys", () => _pet?.OnToyCommand(c)));
        _tray.HideShowRequested += () => Dispatcher.UIThread.Post(() => AppGuard("Tray hide/show", () =>
        {
            if (_pet is null) return;
            if (_pet.IsConcealed) _pet.ShowPet(); else _pet.Conceal(HideReason.UserHide);
        }));
        _tray.SettingsRequested += () => Dispatcher.UIThread.Post(() => AppGuard("Open settings", OpenSettings));
        _tray.FeedRequested += () => Dispatcher.UIThread.Post(() => AppGuard("Tray feed", () => _pet?.FeedFromTray()));
        _tray.RestoreIconsRequested += () => Dispatcher.UIThread.Post(() => AppGuard("Tray restore icons",
            () => _tray?.ShowNotification("Desktop Pet",
                PrankCopy.RestoreMessage(_pet?.RestoreIcons() ?? new RestoreCounts(0, 0)))));
        _tray.IconLost += () => Dispatcher.UIThread.Post(() =>
        {
            _trayAdded = false;
            if (_trayRetry is null) StartTrayRetry();
        });
#if DEBUG
        _tray.DebugOverlayToggleRequested += () => Dispatcher.UIThread.Post(ToggleDebugOverlay);
#endif
        _trayAdded = _tray.Show();
        if (!_trayAdded) StartTrayRetry();
    }

    // D-23: created on demand, one instance, released on close.
    private void OpenSettings()
    {
        if (_settingsHost is null) return;
        if (_settingsWindow is not null) { _settingsWindow.Activate(); return; }
        var win = new SettingsWindow(_settingsHost);
        win.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow = win;
        win.Show();
    }

    // D-12: apply a settings change live, including side effects of a reset. Pet position is never touched.
    private void ApplySettingsChange(AppSettingsFile prev, AppSettingsFile next, string builtin)
    {
        _pet?.ApplySettings(next);

        if (_hotkey is not null && prev.PanicHotkey != next.PanicHotkey)
        {
            if (next.PanicHotkey is null)
            {
                _hotkey.Unregister();
                _panicStatus = "Panic hotkey is off";
            }
            else
            {
                var want = HotkeyCombo.TryParse(next.PanicHotkey, out var parsed) ? parsed : HotkeyCombo.Default;
                if (_hotkey.Active is not { } active || !active.Equals(want)) RegisterPanic(want);
            }
        }

        if (prev.StartWithWindows && !next.StartWithWindows) _settingsHost?.RemoveAutostartIfPresent();

        if (prev.Skin != next.Skin && _pet is not null && _settingsHost is not null
            && next.Skin != _settingsHost.ActiveSkin
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable(PackLocation.EnvVar)))
        {
            try
            {
                PackLoadResult? r = null;
                if (next.Skin is null) r = PackLoader.Load(builtin, null);
                else if (SkinNames.TryResolve(_settingsHost.SkinsFolder, next.Skin, out var dir)) r = PackLoader.Load(builtin, dir);
                string? err = null;
                if (r?.Pack is not null && r.RejectedPackName is null && _pet.TrySwapPack(r.Pack, out err))
                    _settingsHost.SetActiveSkin(next.Skin);
                else
                    LocalLog.Default.Write("WARN", "skin swap on settings change failed"
                        + (err ?? (r is { Problems.Count: > 0 } ? ": " + r.Problems[0] : "")));
            }
            catch (Exception ex) { LocalLog.Default.Write("WARN", "skin swap on settings change failed", ex); }
        }
    }

    // D-14: one one-shot timer, 1.5 s after the pet first appears.
    private void ScheduleFirstRun()
    {
        if (!FirstRunPolicy.ShouldShow(_session.Current.FirstRunDone) || _firstRunTimer is not null || _firstRunWindow is not null) return;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(FirstRunCopy.DelaySeconds) };
        timer.Tick += (_, _) => AppGuard("First run window", () =>
        {
            timer.Stop();
            _firstRunTimer = null;
            if (!FirstRunPolicy.ShouldShow(_session.Current.FirstRunDone)) return;
            var combo = _hotkey?.Active is { } active ? active.Format() : "";
            var win = new FirstRunWindow(combo);
            win.OpenSettingsRequested += () => AppGuard("First run open settings", OpenSettings);
            win.SoundsChecked = SoundsSetting; // before subscribing: showing it changes nothing
            win.SoundsToggled += on => AppGuard("First run sounds", () =>
            {
                if (on == SoundsSetting) return; // the box following the setting, not a choice
                try
                {
                    SetSounds(on, out var error);
                    win.ShowSoundError(error);
                }
                finally { win.SoundsChecked = SoundsSetting; } // whatever happened, the box shows the truth
            });
            // The tray and Settings can switch sounds while this window is open.
            Action<AppSettingsFile, AppSettingsFile> follow = (prev, next) =>
            {
                if ((prev.Sound?.Enabled ?? false) == (next.Sound?.Enabled ?? false)) return;
                win.ShowSoundError(null);
                win.SoundsChecked = next.Sound?.Enabled ?? false;
            };
            _session.Changed += follow;
            win.Closed += (_, _) => { _session.Changed -= follow; _firstRunWindow = null; };
            _firstRunWindow = win;
            _session.TryUpdate(s => s with { FirstRunDone = true }, out _);
            LocalLog.Default.Write("INFO", "first run shown");
            win.Show();
        });
        _firstRunTimer = timer;
        timer.Start();
    }

    private void StartUpdates()
    {
        if (_updatesStarted || _updates is null) return;
        _updatesStarted = true;
        _updates.Start();
    }

    // D-04: one balloon per staged version, never while busy or fullscreen (a blocked call does not consume it).
    private void MaybeNotifyUpdate()
    {
        if (_updates is null || _tray is null || !_trayAdded || _updates.Status != UpdateStatus.Staged) return;
        var quiet = !NotificationStateProbe.IsFullscreenLike(NotificationStateProbe.Read());
        if (_updates.TakeNotification(!quiet) is not null)
            _tray.ShowNotification("Desktop Pet", "Update ready: it installs when you quit.");
    }

    private void AppGuard(string where, Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            try
            {
                if (_pet is not null) _pet.ReportFailure(where, ex);
                else LocalLog.Default.Write("ERROR", where, ex);
            }
            catch { }
        }
    }

    private void CreateHotkey()
    {
        try
        {
            _hotkey = HotkeyWindow.Create();
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("WARN", "Panic hotkey window failed", ex);
            _hotkey = null;
            _panicStatus = "Panic hotkey unavailable";
            return;
        }
        _hotkey.Pressed += () => AppGuard("Panic hotkey", () => _pet?.Conceal(HideReason.Panic));
        var setting = _session.Current.PanicHotkey;
        if (setting is null) { _panicStatus = "Panic hotkey is off"; return; }
        if (!HotkeyCombo.TryParse(setting, out var combo)) combo = HotkeyCombo.Default;
        var result = RegisterPanic(combo);
        if (result != HotkeyRegisterResult.Ok)
        {
            var sentence = _panicStatus;
            var text = _pendingNotice is { } n ? n.Text + " " + sentence : sentence;
            _pendingNotice = new PendingNotice(
                _pendingNotice is null ? "Desktop Pet: panic key unavailable" : _pendingNotice.Title, text);
        }
    }

    private HotkeyRegisterResult RegisterPanic(HotkeyCombo combo)
    {
        if (_hotkey is null) { _panicStatus = "Panic hotkey unavailable"; return HotkeyRegisterResult.Error; }
        var result = _hotkey.Register(combo);
        var text = combo.Format();
        LocalLog.Default.Write("INFO", $"Panic hotkey {text} result={result}");
        _panicStatus = result == HotkeyRegisterResult.Ok
            ? "Panic hotkey: " + text
            : $"Could not register {text}. Another app may be using it. Choose another combination below.";
        return result;
    }

    // One queued notice at most; shown only once the tray icon exists.
    private void FlushNotice()
    {
        if (_pendingNotice is { } n && _tray is not null)
        {
            _tray.ShowNotification(n.Title, n.Text);
            _pendingNotice = null;
        }
    }

    // Prank notices reuse the one-queued-notice slot: shown now when the tray exists, else merged into the pending text.
    private void ShowPrankNotice(DesktopPet.Core.Prank.PrankNotice n)
    {
        var text = PrankCopy.NoticeText(n);
        if (_tray is not null && _trayAdded)
        {
            _tray.ShowNotification("Desktop Pet", text);
            return;
        }
        _pendingNotice = _pendingNotice is { } p ? p with { Text = p.Text + " " + text } : new PendingNotice("Desktop Pet", text);
    }

    // WR-03: the shell's notification area may not be ready yet (autostart at logon). Retry for ~30 s so the
    // user is never left with a pet and no tray menu.
    private void StartTrayRetry()
    {
        const int MaxAttempts = 15;
        var attempts = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) =>
        {
            attempts++;
            if (_tray is null || _tray.Show())
            {
                _trayAdded = true;
                FlushNotice();
                StopTrayRetry();
            }
            else if (attempts >= MaxAttempts)
            {
                StopTrayRetry();
                // TODO(DIST-04): route to local log; stderr is discarded in WinExe
                Console.Error.WriteLine("Tray icon could not be added after " + MaxAttempts + " attempts.");
            }
        };
        _trayRetry = timer;
        timer.Start();
    }

    private void StopTrayRetry()
    {
        _trayRetry?.Stop();
        _trayRetry = null;
    }

#if DEBUG
    private void ToggleDebugOverlay()
    {
        if (_pet is null) return;
        // SetPaused/SetDiagnosticsEnabled are UI-thread only
        if (_overlay is null)
        {
            _overlay = DebugOverlayWindow.Create();
            _pet.DiagnosticsUpdated += OnDiagnostics;
            _pet.SetDiagnosticsEnabled(true);
        }
        else
        {
            _pet.DiagnosticsUpdated -= OnDiagnostics;
            _pet.SetDiagnosticsEnabled(false);
            _overlay.Dispose();
            _overlay = null;
        }
        _tray?.SetDebugOverlayChecked(_overlay is not null);
    }

    private void OnDiagnostics(PetDiagnostics d) => _overlay?.Render(d);
#endif

    private void TogglePause()
    {
        if (_pet is null) return;
        // SetPaused/SetDiagnosticsEnabled are UI-thread only
        _pet.SetPaused(!_pet.IsPaused);
        _tray?.SetPaused(_pet.IsPaused);
    }

    private void OnQuitRequested()
    {
        // confirmQuit=false (settings.json): quit at once. SavePosition then Dispose happen inside Quit().
        if (_pet is { ConfirmQuit: false }) { Quit("tray"); return; }
        // D-14: a repeated Quit while the pet's bubble is open does nothing.
        if (_pet is { QuitPromptActive: true }) return;
        // Bye posts to the UI thread (never destroy windows inside the bubble's own WndProc); the dialog is the
        // fallback when the bubble cannot show or the prompt is closed by HideAll.
        if (_pet is not null && _pet.TryShowQuitBubble(
                () => Dispatcher.UIThread.Post(() => Quit("bubble")),
                () => Dispatcher.UIThread.Post(ShowQuitDialog))) return;
        ShowQuitDialog();
    }

    private void ShowQuitDialog()
    {
        // One dialog only: a second Quit re-activates the open one.
        if (_quitDialog is not null)
        {
            _quitDialog.Activate();
            return;
        }
        var dlg = new QuitDialog();
        dlg.Confirmed += () => Quit("tray");
        dlg.Closed += (_, _) => _quitDialog = null;
        _quitDialog = dlg;
        dlg.Show();
    }

    private bool _restartAfterQuit;

    private bool SoundsSetting => _session.Current.Sound?.Enabled ?? false;

    private void ToggleSound() => SetSounds(!SoundsSetting, out _);

    /// <summary>The one switch-on/off path for the tray and the welcome window; turning on previews in ApplySettings.</summary>
    private bool SetSounds(bool on, out string? error) => _session.TryUpdate(
        s => s with { Sound = (s.Sound ?? new SoundSettings()) with { Enabled = on } }, out error);

    private void Quit(string reason)
    {
        LocalLog.Default.Write("INFO", $"Quit reason={reason}");
        // Every step is isolated so a failing one can never block Shutdown. Order kept: SavePosition, then Dispose.
        try
        {
#if DEBUG
            _overlay?.Dispose();
            _overlay = null;
#endif
        }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: overlay dispose failed", ex); }
        try { StopTrayRetry(); }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: tray retry stop failed", ex); }
        try { _firstRunTimer?.Stop(); _firstRunTimer = null; }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: first-run timer stop failed", ex); }
        try { _firstRunWindow?.Close(); _firstRunWindow = null; }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: first-run window close failed", ex); }
        try { _settingsWindow?.Close(); _settingsWindow = null; }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: settings window close failed", ex); }
        try { _hotkey?.Dispose(); }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: hotkey dispose failed", ex); }
        _hotkey = null;
        try { _noticeSub?.Dispose(); _noticeSub = null; }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: notice subscription dispose failed", ex); }
        try { _updates?.Dispose(); } // cancel the scheduler before the final save; ApplyOnQuit below still works
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: update service dispose failed", ex); }
        try { _pet?.SavePosition(); }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: save position failed", ex); }
        try { _pet?.Dispose(); }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: pet dispose failed", ex); }
        _pet = null;
        try { _tray?.Dispose(); } // NIM_DELETE: no ghost tray icon
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: tray dispose failed", ex); }
        finally
        {
            _tray = null;
            try { if (_restartAfterQuit) _updates?.ApplyOnQuit(restart: true); else _updates?.ApplyOnQuit(); } // D-04: every quit path, after pet and tray are gone, before Shutdown
            catch (Exception ex) { LocalLog.Default.Write("ERROR", "Quit: apply update failed", ex); }
            _lifetime?.Shutdown();
        }
    }

    private void ShowArtError() => ShowError("The pet's art files are missing or damaged. Reinstall Desktop Pet and try again.");

    private void ShowError(string body)
    {
        var ok = new Button { Content = "OK", HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 80 };
        var win = new Window
        {
            Title = "Desktop Pet",
            Width = 420,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 12,
                Children =
                {
                    new TextBlock { Text = "Desktop Pet can't start", FontSize = 18, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    new TextBlock
                    {
                        Text = body,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                    },
                    ok,
                },
            },
        };
        ok.Click += (_, _) => win.Close();
        win.Closed += (_, _) => _lifetime?.Shutdown();
        win.Show();
    }
}

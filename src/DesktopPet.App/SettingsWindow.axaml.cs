using Avalonia.Automation;
using Avalonia.Controls;
using DesktopPet.Core;
using Avalonia.Input;
using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using DesktopPet.Core.Multi;
using DesktopPet.Core.Persistence;
using DesktopPet.Core.Update;

namespace DesktopPet.App;

/// <summary>Settings window part 1 (D-12): every control applies at once via SettingsSession.TryUpdate. Created on demand, unsubscribes on close.</summary>
public partial class SettingsWindow : Window
{
    private static readonly string[] Activities = { "calm", "normal", "chaotic" };
    private static readonly string[] Movements = { MovementModes.TaskbarSetting, MovementModes.DesktopSetting };

    private readonly ISettingsHost _host;
    private readonly ToggleSwitch _confirmQuit, _bubbles, _chase, _sound;
    private readonly TextBlock _soundStatus;
    private readonly ComboBox _activity, _movement;
    private readonly Slider _scale;
    private readonly TextBlock _scaleText;
    private readonly Slider _volume;
    private readonly TextBlock _volumeText, _status;
    private bool _loading;
    private readonly ComboBox _skin;
    private readonly TextBlock _skinStatus, _panicStatus, _comboText, _captureText, _autostartNote;
    private readonly Button _setHotkey, _changeHotkey, _showPet, _reset;
    private readonly ToggleSwitch _autostart;
    private readonly CheckBox _autoUpdate;
    private readonly CheckBox _expressive;
    private readonly CheckBox _workWatch; // "React to how you work": greyed out while Expressive animations is off
    private readonly CheckBox _petPlay; // "Pets play together": greyed out while Expressive animations is off
    private readonly CheckBox _showHouse, _showBowl;
    private readonly CheckBox _balloonHouse;
    private readonly CheckBox _reachWindows; // "Pets go up onto windows" (ADR 0026)
    private readonly ToggleSwitch _playfulDodge, _reactTimeOfDay, _reactBattery, _reactWindows;
    private readonly Button _checkNow, _restartUpdate;
    private readonly TextBlock _updateStatus;
    private readonly HotkeyCapture _capture = new();
    private DispatcherTimer? _resetTimer;
    private DispatcherTimer? _prankStatusTimer;
    private int _skinIndex;
    private List<SkinEntry> _skins = new();
    private readonly Expander _petsSection;
    private readonly StackPanel _petsList;
    private readonly Button _addPet;
    private readonly TextBlock _addPetHint, _petsStatus;
    private readonly RemoveConfirmation _removeConfirm = new();
    private string _petsSignature = "";
    private bool _petsSelfChange;

    public SettingsWindow(ISettingsHost host)
    {
        _host = host;
        AvaloniaXamlLoader.Load(this);
        _confirmQuit = this.FindControl<ToggleSwitch>("ConfirmQuitSwitch")!;
        _bubbles = this.FindControl<ToggleSwitch>("BubblesSwitch")!;
        _chase = this.FindControl<ToggleSwitch>("ChaseSwitch")!;
        _sound = this.FindControl<ToggleSwitch>("SoundSwitch")!;
        _soundStatus = this.FindControl<TextBlock>("SoundStatusLine")!;
        this.FindControl<Button>("TestSoundButton")!.Click += (_, _) => _soundStatus.Text = _host.TestSound();
        _scale = this.FindControl<Slider>("ScaleSlider")!;
        _scaleText = this.FindControl<TextBlock>("ScaleText")!;
        _activity = this.FindControl<ComboBox>("ActivityBox")!;
        _movement = this.FindControl<ComboBox>("MovementBox")!;
        _volume = this.FindControl<Slider>("VolumeSlider")!;
        _volumeText = this.FindControl<TextBlock>("VolumeText")!;
        _status = this.FindControl<TextBlock>("StatusText")!;

        _skin = this.FindControl<ComboBox>("SkinBox")!;
        _skinStatus = this.FindControl<TextBlock>("SkinStatus")!;
        _panicStatus = this.FindControl<TextBlock>("PanicStatus")!;
        _comboText = this.FindControl<TextBlock>("ComboText")!;
        _captureText = this.FindControl<TextBlock>("CaptureText")!;
        _autostartNote = this.FindControl<TextBlock>("AutostartNote")!;
        _setHotkey = this.FindControl<Button>("SetHotkeyButton")!;
        _changeHotkey = this.FindControl<Button>("ChangeHotkeyButton")!;
        _showPet = this.FindControl<Button>("ShowPetButton")!;
        _reset = this.FindControl<Button>("ResetButton")!;
        _autostart = this.FindControl<ToggleSwitch>("AutostartSwitch")!;
        _autoUpdate = this.FindControl<CheckBox>("AutoUpdateCheck")!;
        _expressive = this.FindControl<CheckBox>("ExpressiveCheck")!;
        _workWatch = this.FindControl<CheckBox>("WorkWatchCheck")!;
        _petPlay = this.FindControl<CheckBox>("PetPlayCheck")!;
        _showHouse = this.FindControl<CheckBox>("ShowHouseCheck")!;
        _showBowl = this.FindControl<CheckBox>("ShowBowlCheck")!;
        _balloonHouse = this.FindControl<CheckBox>("BalloonHouseCheck")!;
        _reachWindows = this.FindControl<CheckBox>("ReachWindowsCheck")!;
        _playfulDodge = this.FindControl<ToggleSwitch>("PlayfulDodgeSwitch")!;
        _reactTimeOfDay = this.FindControl<ToggleSwitch>("ReactTimeOfDaySwitch")!;
        _reactBattery = this.FindControl<ToggleSwitch>("ReactBatterySwitch")!;
        _reactWindows = this.FindControl<ToggleSwitch>("ReactWindowsSwitch")!;
        _checkNow = this.FindControl<Button>("CheckNowButton")!;
        _restartUpdate = this.FindControl<Button>("RestartUpdateButton")!;
        _updateStatus = this.FindControl<TextBlock>("UpdateStatusText")!;

        _petsSection = this.FindControl<Expander>("PetsSection")!;
        _petsList = this.FindControl<StackPanel>("PetsList")!;
        _addPet = this.FindControl<Button>("AddPetButton")!;
        _addPetHint = this.FindControl<TextBlock>("AddPetHint")!;
        _petsStatus = this.FindControl<TextBlock>("PetsStatus")!;

        Refresh();

        _addPet.Click += (_, _) => OnAddPetClick();
        _skin.ItemTemplate = PetChoiceTemplate();
        NamePetItems(_skin);
        _skin.SelectionChanged += (_, _) => OnSkinChanged();
        this.FindControl<Button>("RefreshSkinsButton")!.Click += (_, _) => { LoadSkins(); };
        this.FindControl<Button>("OpenSkinsButton")!.Click += (_, _) => host.OpenSkinsFolder();
        this.FindControl<Button>("OpenLogsButton")!.Click += (_, _) => host.OpenLogsFolder();
        _autoUpdate.IsCheckedChanged += (_, _) => Apply(s => s with { AutoUpdate = _autoUpdate.IsChecked == true });
        _expressive.IsCheckedChanged += (_, _) => Apply(s => s with { ExpressiveAnimations = _expressive.IsChecked == true });
        _expressive.IsCheckedChanged += (_, _) => _workWatch.IsEnabled = _expressive.IsChecked == true;
        _workWatch.IsCheckedChanged += (_, _) => Apply(s => s with { ReactToWork = _workWatch.IsChecked == true });
        _expressive.IsCheckedChanged += (_, _) => _petPlay.IsEnabled = _expressive.IsChecked == true;
        _petPlay.IsCheckedChanged += (_, _) => Apply(s => s with { PetsPlayTogether = _petPlay.IsChecked == true });
        _showHouse.IsCheckedChanged += (_, _) => Apply(s => s with { ShowHouse = _showHouse.IsChecked == true });
        _showBowl.IsCheckedChanged += (_, _) => Apply(s => s with { ShowBowl = _showBowl.IsChecked == true });
        _balloonHouse.IsCheckedChanged += (_, _) => Apply(s => s with { BalloonHouse = _balloonHouse.IsChecked == true });
        _reachWindows.IsCheckedChanged += (_, _) => Apply(s => s with { ReachWindows = _reachWindows.IsChecked == true });
        _playfulDodge.IsCheckedChanged += (_, _) => Apply(s => s with { PlayfulDodge = _playfulDodge.IsChecked == true });
        _reactTimeOfDay.IsCheckedChanged += (_, _) => Apply(s => s with { ReactTimeOfDay = _reactTimeOfDay.IsChecked == true });
        _reactBattery.IsCheckedChanged += (_, _) => Apply(s => s with { ReactBattery = _reactBattery.IsChecked == true });
        _reactWindows.IsCheckedChanged += (_, _) => Apply(s => s with { ReactWindows = _reactWindows.IsChecked == true });
        _checkNow.Click += (_, _) => host.CheckNow();
        _restartUpdate.Click += (_, _) => host.RestartToUpdate();
        _showPet.Click += (_, _) => { host.ShowPet(); RefreshPetAndStartup(); };
        _reset.Click += (_, _) => OnResetClick();
        _changeHotkey.Click += (_, _) => StartCapture();
        _setHotkey.Click += (_, _) => SetHotkey();
        KeyDown += OnWindowKeyDown;
        Activated += (_, _) => RefreshPetAndStartup();
        Activated += (_, _) => _soundStatus.Text = _host.SoundStatusText; // the Windows mixer may have changed meanwhile
        _autostart.IsCheckedChanged += (_, _) => OnAutostartToggled();
        foreach (var kind in PrankKinds)
        {
            var k = kind;
            PrankToggle(k).IsCheckedChanged += (_, _) => OnPrankToggled(k);
        }

        _confirmQuit.IsCheckedChanged += (_, _) => Apply(s => s with { ConfirmQuit = _confirmQuit.IsChecked == true });
        _bubbles.IsCheckedChanged += (_, _) => Apply(s => s with { Bubbles = _bubbles.IsChecked == true });
        _chase.IsCheckedChanged += (_, _) => Apply(s => s with { Chase = _chase.IsChecked == true });
        _scale.ValueChanged += (_, _) => _scaleText.Text = ScaleLabel(ScalePolicy.NormalizeUserPercent((int)Math.Round(_scale.Value)));
        // Like the volume slider: the label follows the drag, the size is committed on release or keyboard.
        _scale.PointerCaptureLost += (_, _) => CommitScale();
        _scale.KeyUp += (_, _) => CommitScale();
        _activity.SelectionChanged += (_, _) =>
        {
            var i = _activity.SelectedIndex;
            if (i >= 0) Apply(s => s with { Activity = Activities[i] });
        };
        _movement.SelectionChanged += (_, _) =>
        {
            var i = _movement.SelectedIndex;
            if (i >= 0) Apply(s => s with { Movement = Movements[i] });
        };
        _sound.IsCheckedChanged += (_, _) =>
            Apply(s => s with { Sound = (s.Sound ?? new SoundSettings()) with { Enabled = _sound.IsChecked == true } });
        _volume.ValueChanged += (_, _) => _volumeText.Text = ((int)_volume.Value).ToString();
        // Commit on release / keyboard, not per drag tick.
        _volume.PointerCaptureLost += (_, _) => CommitVolume();
        _volume.KeyUp += (_, _) => CommitVolume();

        host.Session.Changed += OnChanged;
        host.UpdateStatusChanged += OnUpdateStatusChanged;
        host.PetsChanged += OnPetsChanged;
        // The prank status lines follow the live state (using the PC, next prank in N min) while the window is open.
        _prankStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _prankStatusTimer.Tick += (_, _) => RefreshPrankStatusLines();
        _prankStatusTimer.Start();
        Closed += (_, _) =>
        {
            _prankStatusTimer?.Stop();
            _prankStatusTimer = null;
            host.Session.Changed -= OnChanged;
            host.UpdateStatusChanged -= OnUpdateStatusChanged;
            host.PetsChanged -= OnPetsChanged;
            StopResetTimer();
            host.Session.Disarm();
            _capture.Cancel();
            host.EndHotkeyCapture();
        };
    }

    private void OnUpdateStatusChanged()
    {
        if (Dispatcher.UIThread.CheckAccess()) RefreshUpdateRow();
        else Dispatcher.UIThread.Post(RefreshUpdateRow);
    }

    private void RefreshUpdateRow()
    {
        var autoOn = _host.Session.Current.AutoUpdate;
        _updateStatus.Text = _host.UpdateStatusText;
        _restartUpdate.IsVisible = _host.UpdateReady;
        _checkNow.IsEnabled = _host.AutoUpdateAvailable && autoOn && _host.CanCheckNow;
        string? why = !_host.AutoUpdateAvailable ? UpdateCopy.StatusLine(UpdateStatus.NotConfigured, null, "")
            : !autoOn ? UpdateCopy.StatusLine(UpdateStatus.Off, null, "")
            : null;
        ToolTip.SetTip(_checkNow, why);
    }

    private static string ScaleLabel(int percent) => $"Pet size: {percent}%";

    private void CommitScale()
    {
        if (_loading) return;
        var p = ScalePolicy.NormalizeUserPercent((int)Math.Round(_scale.Value));
        if (p == _host.Session.Current.PetScale) return;
        Apply(s => s with { PetScale = p });
    }

    private void CommitVolume()
    {
        if (_loading) return;
        var v = (int)Math.Round(_volume.Value);
        Apply(s => s with { Sound = (s.Sound ?? new SoundSettings()) with { Volume = v } });
    }

    private void OnChanged(AppSettingsFile previous, AppSettingsFile next)
    {
        if (Dispatcher.UIThread.CheckAccess()) Refresh();
        else Dispatcher.UIThread.Post(Refresh);
    }

    private void Apply(Func<AppSettingsFile, AppSettingsFile> edit)
    {
        if (_loading) return;
        if (_host.Session.TryUpdate(edit, out var error))
        {
            _status.Text = "";
            return;
        }
        _status.Text = error ?? "Could not save settings.";
        Refresh(); // revert the control to the stored value
    }

    private void Refresh()
    {
        var c = _host.Session.Current;
        var sound = c.Sound ?? new SoundSettings();
        _loading = true;
        try
        {
            _confirmQuit.IsChecked = c.ConfirmQuit;
            _bubbles.IsChecked = c.Bubbles;
            _chase.IsChecked = c.Chase;
            _scale.Value = c.PetScale;
            _scaleText.Text = ScaleLabel(c.PetScale);
            _activity.SelectedIndex = Array.IndexOf(Activities, c.Activity);
            _movement.SelectedIndex = Array.IndexOf(Movements, MovementModes.ToSetting(MovementModes.Parse(c.Movement)));
            _sound.IsChecked = sound.Enabled;
            _soundStatus.Text = _host.SoundStatusText;
            _volume.Value = sound.Volume;
            _volume.IsEnabled = sound.Enabled;
            _volumeText.Text = sound.Volume.ToString();
            _autoUpdate.IsChecked = c.AutoUpdate;
            _expressive.IsChecked = c.ExpressiveAnimations;
            _workWatch.IsChecked = c.ReactToWork;
            _workWatch.IsEnabled = c.ExpressiveAnimations;
            _petPlay.IsChecked = c.PetsPlayTogether;
            _showHouse.IsChecked = c.ShowHouse;
            _showBowl.IsChecked = c.ShowBowl;
            _balloonHouse.IsChecked = c.BalloonHouse;
            _reachWindows.IsChecked = c.ReachWindows;
            _petPlay.IsEnabled = c.ExpressiveAnimations;
            _playfulDodge.IsChecked = c.PlayfulDodge;
            _reactTimeOfDay.IsChecked = c.ReactTimeOfDay;
            _reactBattery.IsChecked = c.ReactBattery;
            _reactWindows.IsChecked = c.ReactWindows;
        }
        finally { _loading = false; }
        LoadSkins();
        RefreshPets(force: false);
        RefreshUpdateRow();
        _comboText.Text = "Combination: " + (string.IsNullOrEmpty(c.PanicHotkey) ? "Off" : c.PanicHotkey);
        _panicStatus.Text = _host.PanicStatusText;
        RefreshPetAndStartup();
    }

    private static readonly PrankKind[] PrankKinds = { PrankKind.Icons, PrankKind.Cursor, PrankKind.Windows };

    private ToggleSwitch PrankToggle(PrankKind kind) => this.FindControl<ToggleSwitch>(kind switch
    {
        PrankKind.Icons => "IconPranks",
        PrankKind.Cursor => "CursorPranks",
        _ => "WindowPranks",
    })!;

    private TextBlock PrankStatusBlock(PrankKind kind) => this.FindControl<TextBlock>(kind switch
    {
        PrankKind.Icons => "IconPrankStatus",
        PrankKind.Cursor => "CursorPrankStatus",
        _ => "WindowPrankStatus",
    })!;

    private TextBlock PrankNoteBlock(PrankKind kind) => this.FindControl<TextBlock>(kind switch
    {
        PrankKind.Icons => "IconPrankNote",
        PrankKind.Cursor => "CursorPrankNote",
        _ => "WindowPrankNote",
    })!;

    /// <summary>Stored flag for a kind (display only; flags change solely through PrankToggleFlow results).</summary>
    private static bool StoredPrankFlag(AppSettingsFile c, PrankKind kind)
    {
        var p = c.Pranks ?? new PrankSettings();
        return kind switch { PrankKind.Icons => p.Icons, PrankKind.Cursor => p.Cursor, _ => p.Windows };
    }

    /// <summary>Status text only (toggles untouched), so a refresh never interferes with a click in progress.</summary>
    private void RefreshPrankStatusLines()
    {
        try
        {
            foreach (var kind in PrankKinds)
            {
                var status = _host.PrankStatus(kind);
                var block = PrankStatusBlock(kind);
                if (block.Text != status) block.Text = status;
            }
        }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("WARN", "prank status refresh failed", ex);
            _prankStatusTimer?.Stop();
        }
    }

    private void RefreshPranks()
    {
        var c = _host.Session.Current;
        _loading = true;
        try
        {
            foreach (var kind in PrankKinds)
            {
                var label = PrankCopy.Label(kind);
                var status = _host.PrankStatus(kind);
                var available = _host.PrankToggleAvailable(kind);
                var toggle = PrankToggle(kind);
                toggle.Content = label;
                toggle.IsEnabled = available;
                toggle.IsChecked = StoredPrankFlag(c, kind);
                PrankStatusBlock(kind).Text = status;
                PrankNoteBlock(kind).IsVisible = !available; // D-10: stays while unverified, hidden only for a verified kind
                AutomationProperties.SetName(toggle, label + ", " + status);
            }
        }
        finally { _loading = false; }
    }

    private async void OnPrankToggled(PrankKind kind)
    {
        if (_loading) return;
        var wantOn = PrankToggle(kind).IsChecked == true;
        try
        {
            var step = PrankToggleFlow.Begin(_host.Session.Current, kind, wantOn);
            if (step.NeedsConsent)
            {
                var dialog = new PrankConsentWindow(kind, _host.PanicComboText);
                await dialog.ShowDialog(this);
                var turnOn = dialog.Result;
                Apply(s => PrankToggleFlow.CompleteConsent(s, kind, turnOn));
            }
            else Apply(s => PrankToggleFlow.Begin(s, kind, wantOn).Settings);
        }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("WARN", "prank toggle failed", ex);
            _status.Text = "Could not change that setting.";
        }
        RefreshPranks(); // the switch returns to its stored state on refusal or "Not now"
    }

    private void RefreshPetAndStartup()
    {
        RefreshPranks();
        _showPet.IsEnabled = _host.PetConcealed;
        var st = _host.GetAutostartState();
        // Availability and the disabled reason come from SettingsHost (06-SPIKE A1/A2 gate, AutostartLayoutVerified).
        _loading = true;
        try
        {
            _autostart.IsEnabled = st.Available;
            _autostart.IsChecked = st.Enabled;
        }
        finally { _loading = false; }
        _autostartNote.Text = st.DisabledInTaskManager
            ? "Disabled in Task Manager. Re-enable it there."
            : (st.Available ? "" : st.DisabledReason ?? "");
    }

    private void OnAutostartToggled()
    {
        if (_loading) return;
        var want = _autostart.IsChecked == true;
        if (_host.TrySetAutostart(want, out var error)) { _status.Text = ""; return; }
        _status.Text = error ?? "Could not change start with Windows.";
        RefreshPetAndStartup();
    }

    private void LoadSkins()
    {
        _loading = true;
        try
        {
            _skins = _host.ListSkins().ToList();
            var items = new List<PetChoice> { new(PetsPanelModel.BuiltInCatLabel, null) };
            items.AddRange(_skins.Select(s => new PetChoice(s.DisplayName, s.FolderName)));
            _skin.ItemsSource = items;
            var saved = _host.Session.Current.Skin;
            var idx = saved == null ? 0 : items.FindIndex(i => i.Tag == saved);
            _skinIndex = idx < 0 ? 0 : idx;
            _skin.SelectedIndex = _skinIndex;
            var locked = _host.SkinSelectionLockedReason;
            _skin.IsEnabled = locked == null;
            if (locked != null) _skinStatus.Text = locked;
        }
        finally { _loading = false; }
    }

    private void OnSkinChanged()
    {
        if (_loading || _skin.SelectedItem is not PetChoice item) return;
        var folder = item.Tag;
        if (_host.TrySelectSkin(folder, out var error)) { _skinStatus.Text = ""; _skinIndex = _skin.SelectedIndex; return; }
        _skinStatus.Text = error ?? "That skin pack cannot be used.";
        _loading = true;
        try { _skin.SelectedIndex = _skinIndex; }
        finally { _loading = false; }
    }

    // ---- Pets section (plan 11-12). Every rule comes from PetsPanelModel; the window only builds controls.

    private void OnPetsChanged()
    {
        if (_petsSelfChange) return;
        if (Dispatcher.UIThread.CheckAccess()) RefreshPets(force: false);
        else Dispatcher.UIThread.Post(() => RefreshPets(force: false));
    }

    private void OnAddPetClick()
    {
        _petsStatus.Text = _host.AddPet(out _) ? "" : "A pet could not be added.";
        RefreshPets(force: true);
    }

    private string PetsSignature(IReadOnlyList<PetListItem> pets)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(_host.MaxPets).Append('|');
        foreach (var p in pets)
            sb.Append(p.Id).Append('\u001f').Append(p.Name).Append('\u001f').Append(p.SkinName).Append('\u001e');
        sb.Append('|').Append(_removeConfirm.StateOf(0)).Append(_host.SkinSelectionLockedReason);
        return sb.ToString();
    }

    private void RefreshPets(bool force)
    {
        var max = _host.MaxPets;
        var visible = PetsPanelModel.SectionVisible(max);
        _petsSection.IsVisible = visible;
        if (!visible) return;
        var pets = _host.Pets;
        var sig = PetsSignature(pets) + PendingConfirmKey(pets);
        if (!force && sig == _petsSignature) return;
        _petsSignature = sig;

        var count = pets.Count;
        _addPet.IsEnabled = _host.CanAddPet && PetsPanelModel.CanAdd(count, max);
        _addPetHint.Text = PetsPanelModel.AddHint(count, max);

        var skins = _host.ListSkins().ToList();
        var locked = _host.SkinSelectionLockedReason;
        _petsList.Children.Clear();
        foreach (var pet in pets) _petsList.Children.Add(BuildPetRow(pet, count, skins, locked));
    }

    private string PendingConfirmKey(IReadOnlyList<PetListItem> pets)
    {
        foreach (var p in pets)
            if (_removeConfirm.StateOf(p.Id) == PetRowState.Confirm) return "|confirm" + p.Id;
        return "";
    }

    private Control BuildPetRow(PetListItem pet, int count, List<SkinEntry> skins, string? locked)
    {
        var id = pet.Id;
        var row = new StackPanel { Spacing = 4 };

        var name = new TextBox
        {
            Text = pet.Name,
            MaxLength = PetLimits.MaxNameLength,
            Width = 200,
        };
        AutomationProperties.SetName(name, "Pet name");
        var lastSaved = pet.Name;
        void CommitName()
        {
            var next = PetsPanelModel.NormalizeName(name.Text, id);
            if (next == lastSaved) { name.Text = next; return; }
            _petsSelfChange = true;
            bool ok;
            try { ok = _host.RenamePet(id, next); }
            finally { _petsSelfChange = false; }
            if (ok) { lastSaved = next; name.Text = next; _petsStatus.Text = ""; _petsSignature = PetsSignature(_host.Pets) + PendingConfirmKey(_host.Pets); }
            else { _petsStatus.Text = "The name could not be saved."; RefreshPets(force: true); }
        }
        name.LostFocus += (_, _) => CommitName();
        name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { CommitName(); e.Handled = true; } };

        var top = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
        top.Children.Add(name);
        if (_removeConfirm.StateOf(id) == PetRowState.Confirm)
        {
            top.Children.Add(new TextBlock { Text = PetsPanelModel.ConfirmPrompt, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
            var yes = new Button { Content = PetsPanelModel.ConfirmYes };
            yes.Click += (_, _) => OnRemoveConfirmed(id);
            var cancel = new Button { Content = PetsPanelModel.ConfirmCancel };
            cancel.Click += (_, _) => { _removeConfirm.Cancel(); RefreshPets(force: true); };
            top.Children.Add(yes);
            top.Children.Add(cancel);
        }
        else
        {
            var remove = new Button { Content = "Remove", IsEnabled = PetsPanelModel.RemoveEnabled(id) };
            AutomationProperties.SetName(remove, "Remove pet");
            remove.Click += (_, _) => { _removeConfirm.Press(id); RefreshPets(force: true); };
            top.Children.Add(remove);
        }
        row.Children.Add(top);

        var current = pet.SkinName;
        var items = new List<PetChoice>
        {
            new(PetsPanelModel.BuiltInCatLabel, id == 0 ? null : BuiltInSkins.Cat),
        };
        items.AddRange(skins.Select(s => new PetChoice(s.DisplayName, s.FolderName)));
        var combo = new ComboBox { ItemTemplate = PetChoiceTemplate(), ItemsSource = items, IsEnabled = locked == null };
        NamePetItems(combo);
        AutomationProperties.SetName(combo, "Pet skin");
        var idx = string.IsNullOrEmpty(current) ? 0 : items.FindIndex(i => i.Tag == current);
        combo.SelectedIndex = idx < 0 ? 0 : idx;
        var settled = combo.SelectedIndex;
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is not PetChoice item || combo.SelectedIndex == settled) return;
            if (_host.TrySetPetSkin(id, item.Tag, out var error)) { _petsStatus.Text = ""; settled = combo.SelectedIndex; }
            else { _petsStatus.Text = error ?? "That skin pack cannot be used."; RefreshPets(force: true); }
        };
        row.Children.Add(combo);

        var hints = new List<string>();
        if (!PetsPanelModel.RemoveEnabled(id)) hints.Add(PetsPanelModel.RemoveHint(id));
        if (hints.Count > 0)
            row.Children.Add(new TextBlock { Text = string.Join(". ", hints), TextWrapping = Avalonia.Media.TextWrapping.Wrap, Opacity = 0.7 });
        return new Border { Padding = new Avalonia.Thickness(0, 4), Child = row };
    }

    private void OnRemoveConfirmed(int id)
    {
        if (_removeConfirm.Confirm(id) is { } remove)
            _petsStatus.Text = _host.RemovePet(remove) ? "" : "The pet could not be removed.";
        RefreshPets(force: true);
    }

    private void OnResetClick()
    {
        if (_resetTimer == null)
        {
            _host.Session.ArmReset();
            _reset.Content = "Click again to confirm";
            _resetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _resetTimer.Tick += (_, _) =>
            {
                StopResetTimer();
                _host.Session.Disarm();
            };
            _resetTimer.Start();
            return;
        }
        StopResetTimer();
        if (!_host.Session.ConfirmReset(out var error) && error != null) _status.Text = error;
    }

    private void StopResetTimer()
    {
        _resetTimer?.Stop();
        _resetTimer = null;
        _reset.Content = "Reset to defaults";
    }

    private void StartCapture()
    {
        _host.BeginHotkeyCapture();
        _capture.Begin();
        _setHotkey.IsEnabled = false;
        _captureText.Text = "Press the new combination. Esc cancels.";
    }

    private void EndCapture()
    {
        _capture.Cancel();
        _host.EndHotkeyCapture();
        _setHotkey.IsEnabled = false;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (!_capture.IsActive) return;
        e.Handled = true;
        if (e.Key == Key.Escape) { EndCapture(); _captureText.Text = "Cancelled."; _panicStatus.Text = _host.PanicStatusText; return; }
        if (e.KeyModifiers.HasFlag(KeyModifiers.Meta)) { _captureText.Text = "The Windows key cannot be used."; return; }
        var mods = (HotkeyModifiers)0;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control)) mods |= HotkeyModifiers.Ctrl;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt)) mods |= HotkeyModifiers.Alt;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) mods |= HotkeyModifiers.Shift;
        var st = _capture.Feed(mods, AvaloniaKeyNames.TryGet(e.Key));
        _captureText.Text = st == CaptureStatus.Ready && _capture.Candidate is { } c ? c.Format() : (_capture.Message ?? "Press the new combination. Esc cancels.");
        _setHotkey.IsEnabled = st == CaptureStatus.Ready;
    }

    private void SetHotkey()
    {
        var combo = _capture.Accept();
        if (combo is not { } cb) return;
        var result = _host.TrySetPanicHotkey(cb, out var message);
        if (result == HotkeyRegisterResult.Ok)
        {
            _host.Session.TryUpdate(s => s with { PanicHotkey = cb.Format() }, out _);
            _captureText.Text = "Panic hotkey set to " + cb.Format();
        }
        else _captureText.Text = message ?? "Could not register that combination.";
        _host.EndHotkeyCapture();
        _setHotkey.IsEnabled = false;
        Refresh();
    }
}

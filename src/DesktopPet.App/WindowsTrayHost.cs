using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>
/// The only ITrayHost. Spike A: Avalonia's TrayIcon exposes no way to open its menu from a left click
/// (D-10), so this wraps the raw Shell_NotifyIcon implementation in Platform.Windows.
/// </summary>
public sealed class WindowsTrayHost : ITrayHost
{
    private readonly NativeTrayIcon _icon;

    public event Action? PauseToggleRequested;
    public event Action? DebugOverlayToggleRequested;
    public event Action? QuitRequested;
    public event Action? HideShowRequested;
    public event Action? FeedRequested;
    public event Action? SettingsRequested;
    public event Action? RestoreIconsRequested;
    public event Action? SoundToggleRequested;
    public event Action? RestartToUpdateRequested;
    public event Action? IconLost;
    public event Action<TrayCommand>? ToyRequested;

    public Func<TrayMenuState>? MenuStateProvider { set => _icon.StateProvider = value; }

    public WindowsTrayHost()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "assets", "placeholder");
        var active = TrayIconImaging.LoadFace(dir, NativeTrayIcon.SmallIconSize());
        _icon = new NativeTrayIcon(active, TrayIconImaging.Dim(active));
        _icon.PauseToggleRequested += () => PauseToggleRequested?.Invoke();
        _icon.DebugOverlayToggleRequested += () => DebugOverlayToggleRequested?.Invoke();
        _icon.QuitRequested += () => QuitRequested?.Invoke();
        _icon.HideShowRequested += () => HideShowRequested?.Invoke();
        _icon.FeedRequested += () => FeedRequested?.Invoke();
        _icon.SettingsRequested += () => SettingsRequested?.Invoke();
        _icon.RestoreIconsRequested += () => RestoreIconsRequested?.Invoke();
        _icon.SoundToggleRequested += () => SoundToggleRequested?.Invoke();
        _icon.RestartToUpdateRequested += () => RestartToUpdateRequested?.Invoke();
        _icon.IconLost +=() => IconLost?.Invoke();
        _icon.ToyRequested += c => ToyRequested?.Invoke(c);
    }

    public bool Show() => _icon.Show();
    public void SetPaused(bool paused) => _icon.SetPaused(paused);
    public void ShowNotification(string title, string text) => _icon.ShowBalloon(title, text);
    public void SetDebugOverlayChecked(bool on) => _icon.SetDebugOverlayChecked(on);
    public void Dispose() => _icon.Dispose();
}

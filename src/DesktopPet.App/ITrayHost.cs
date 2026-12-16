using DesktopPet.Core.Settings;

namespace DesktopPet.App;

/// <summary>Tray abstraction (macOS gets its own implementation later). All members are UI-thread only.</summary>
public interface ITrayHost : IDisposable
{
    /// <summary>Adds the icon (active image, tooltip "Desktop Pet"). Idempotent. Returns false if the shell refused it.</summary>
    bool Show();

    /// <summary>Swaps to the dimmed icon, tooltip "Desktop Pet (paused)" and the Resume label.</summary>
    void SetPaused(bool paused);

    /// <summary>Debug builds only: reflects the overlay state in the menu check mark.</summary>
    void SetDebugOverlayChecked(bool on);

    /// <summary>Non-blocking balloon notification; no-op if the icon was not added. UI-thread only.</summary>
    void ShowNotification(string title, string text);

    event Action? PauseToggleRequested;
    event Action? DebugOverlayToggleRequested;
    event Action? QuitRequested;
    event Action? HideShowRequested;
    event Action? FeedRequested;
    event Action? SettingsRequested;
    event Action? RestoreIconsRequested;

    /// <summary>0.3.1: the "Play sounds" item and "Restart to update".</summary>
    event Action? SoundToggleRequested;
    event Action? RestartToUpdateRequested;

    /// <summary>Toys (0.3.0): ThrowBall, LaserPointer, GiveTreat or PutToysAway was picked.</summary>
    event Action<TrayCommand>? ToyRequested;

    /// <summary>Called each time the menu opens to pull fresh item state (UI thread).</summary>
    Func<TrayMenuState>? MenuStateProvider { set; }

    /// <summary>Raised when the icon vanished (Explorer restart) and could not be re-added.</summary>
    event Action? IconLost;
}

using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Settings;

namespace DesktopPet.App;

/// <summary>D-14: first-run welcome. Static copy from FirstRunCopy; no timers, animation or controller references.</summary>
public partial class FirstRunWindow : Window
{
    public event Action? OpenSettingsRequested;

    /// <summary>ADR 0019: the user ticked or unticked the sound checkbox. The app owns the setting.</summary>
    public event Action<bool>? SoundsToggled;

    /// <summary>The checkbox state. The app sets it to the current setting before it listens, so showing it changes nothing.</summary>
    public bool SoundsChecked
    {
        get => this.FindControl<CheckBox>("SoundCheckBox")?.IsChecked == true;
        set { if (this.FindControl<CheckBox>("SoundCheckBox") is { } box) box.IsChecked = value; }
    }

    /// <summary>The line under the checkbox when the choice could not be saved; null hides it.</summary>
    public void ShowSoundError(string? error)
    {
        if (this.FindControl<TextBlock>("SoundErrorText") is not { } line) return;
        line.Text = error;
        line.IsVisible = error is not null;
    }

    public FirstRunWindow() : this("") { }

    public FirstRunWindow(string panicComboText)
    {
        AvaloniaXamlLoader.Load(this);
        try
        {
            this.FindControl<TextBlock>("HeadingText")!.Text = FirstRunCopy.Heading;
            var bullets = FirstRunCopy.Bullets(panicComboText);
            for (var i = 0; i < bullets.Count; i++)
                this.FindControl<TextBlock>("Bullet" + (i + 1))!.Text = "• " + bullets[i];

            var gotIt = this.FindControl<Button>("GotItButton")!;
            var open = this.FindControl<Button>("OpenSettingsButton")!;
            gotIt.Content = FirstRunCopy.GotIt;
            open.Content = FirstRunCopy.OpenSettings;
            var sound = this.FindControl<CheckBox>("SoundCheckBox")!;
            sound.Content = FirstRunCopy.SoundCheckbox;
            AutomationProperties.SetName(sound, FirstRunCopy.SoundCheckbox);
            sound.IsCheckedChanged += (_, _) => SoundsToggled?.Invoke(sound.IsChecked == true);
            AutomationProperties.SetName(this, "Welcome to Desktop Pet");
            AutomationProperties.SetName(gotIt, FirstRunCopy.GotIt);
            AutomationProperties.SetName(open, FirstRunCopy.OpenSettings);

            gotIt.Click += (_, _) => SafeClose(false);
            open.Click += (_, _) => SafeClose(true);
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; SafeClose(false); }
            };
            Opened += (_, _) => gotIt.Focus();
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("ERROR", "FirstRunWindow init failed", ex);
        }
    }

    private void SafeClose(bool openSettings)
    {
        try
        {
            if (openSettings) OpenSettingsRequested?.Invoke();
            Close();
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("ERROR", "FirstRunWindow close failed", ex);
        }
    }
}

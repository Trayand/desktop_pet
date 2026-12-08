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

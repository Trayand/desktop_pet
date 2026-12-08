using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using DesktopPet.Core;
using DesktopPet.Core.Settings;

namespace DesktopPet.App;

/// <summary>D-06: one-time "are you sure" modal. Result is true only when "Turn on" is clicked; Esc, close and "Not now" leave it false.</summary>
public partial class PrankConsentWindow : Window
{
    /// <summary>Designer / loader constructor.</summary>
    public PrankConsentWindow() : this(PrankKind.Icons, null) { }

    public PrankConsentWindow(PrankKind kind, string? panicComboText)
    {
        AvaloniaXamlLoader.Load(this);
        var title = PrankCopy.ConsentTitle(kind);
        this.FindControl<TextBlock>("Heading")!.Text = title;
        var bullets = this.FindControl<StackPanel>("Bullets")!;
        foreach (var line in PrankCopy.ConsentBullets(kind, panicComboText))
            bullets.Children.Add(new TextBlock { Text = line, TextWrapping = Avalonia.Media.TextWrapping.Wrap });

        var turnOn = this.FindControl<Button>("TurnOnButton")!;
        var notNow = this.FindControl<Button>("NotNowButton")!;
        turnOn.Content = PrankCopy.TurnOn;
        notNow.Content = PrankCopy.NotNow;
        AutomationProperties.SetName(this, title);
        AutomationProperties.SetName(turnOn, PrankCopy.TurnOn);
        AutomationProperties.SetName(notNow, PrankCopy.NotNow);

        turnOn.Click += (_, _) => { Result = true; Close(); };
        notNow.Click += (_, _) => Close();
        Opened += (_, _) => notNow.Focus(); // safe default
    }

    /// <summary>True only when the user clicked "Turn on".</summary>
    public bool Result { get; private set; }
}

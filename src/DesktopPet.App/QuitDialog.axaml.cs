using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>D-12: small non-modal confirmation. Enter = Quit (IsDefault, "Bye!"), Esc = Cancel (IsCancel, "Stay"). Borderless speech-bubble card; drag it by the body.</summary>
public partial class QuitDialog : Window
{
    public event Action? Confirmed;

    public QuitDialog()
    {
        AvaloniaXamlLoader.Load(this);
        var cancel = this.FindControl<Button>("CancelButton")!;
        var quit = this.FindControl<Button>("QuitButton")!;
        TryLoadFace();
        PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && e.Source is not Button) BeginMoveDrag(e);
        };
        cancel.Click += (_, _) => Close();
        quit.Click += (_, _) =>
        {
            Confirmed?.Invoke();
            Close();
        };
        Opened += (_, _) =>
        {
            CenterOnCursorMonitor();
            quit.Focus(); // default focus on Quit so Enter works at once
        };
    }

    private void TryLoadFace()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "assets", "placeholder", "tray_face_32.png");
            if (File.Exists(path)) this.FindControl<Image>("Face")!.Source = new Bitmap(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // decoration only: the dialog works without the face
        }
    }

    private void CenterOnCursorMonitor()
    {
        var monitors = MonitorProvider.GetMonitors();
        var cursor = MonitorProvider.GetCursorPosition();
        var mon = MonitorLayoutMath.FindMonitorForAnchor(monitors, cursor)
                  ?? monitors.FirstOrDefault(m => m.IsPrimary);
        if (mon is null) return;
        var w = (int)Math.Round(Bounds.Width * RenderScaling);
        var h = (int)Math.Round(Bounds.Height * RenderScaling);
        var area = mon.WorkArea;
        Position = new PixelPoint(
            area.Left + (area.Right - area.Left - w) / 2,
            area.Top + (area.Bottom - area.Top - h) / 2);
    }
}

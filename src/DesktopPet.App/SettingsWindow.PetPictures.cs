using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>ADR 0021: each pet in the two pickers shows a small picture beside its name.</summary>
public partial class SettingsWindow
{
    private const int PictureSize = 32;
    private readonly Dictionary<FrameBuffer, Bitmap> _pictures = new();

    /// <summary>One picker entry: the name shown and the skin it selects.</summary>
    private sealed record PetChoice(string Label, string? Tag)
    {
        public override string ToString() => Label; // what screen readers announce
    }

    // A template, not item controls: the closed box then draws its own copy, and only drawn rows read their picture.
    private FuncDataTemplate<PetChoice> PetChoiceTemplate() => new((choice, _) =>
    {
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
        if (choice is null) return row;
        var image = new Image { Width = PictureSize, Height = PictureSize, Source = Picture(choice.Tag), Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.HighQuality);
        AutomationProperties.SetAccessibilityView(image, AccessibilityView.Raw); // decoration: the name says it
        row.Children.Add(image);
        row.Children.Add(new TextBlock { Text = choice.Label, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
        return row;
    }, supportsRecycling: false);

    // The items are records, so each row of the open list is named here for screen readers.
    private static void NamePetItems(ComboBox combo) => combo.ContainerPrepared += (_, e) =>
    {
        if (combo.ItemsView[e.Index] is PetChoice choice) AutomationProperties.SetName(e.Container, choice.Label);
    };

    private Bitmap? Picture(string? skin)
    {
        if (_host.SkinPicture(skin) is not { } frame) return null;
        if (_pictures.TryGetValue(frame, out var known)) return known;
        var pinned = System.Runtime.InteropServices.GCHandle.Alloc(frame.Bgra, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            // The constructor copies the pixels.
            return _pictures[frame] = new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, pinned.AddrOfPinnedObject(),
                new PixelSize(frame.Width, frame.Height), new Vector(96, 96), frame.Width * 4);
        }
        finally { pinned.Free(); }
    }
}

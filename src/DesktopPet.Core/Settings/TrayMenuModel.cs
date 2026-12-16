namespace DesktopPet.Core.Settings;

/// <summary>Stable tray command ids (also used as native menu ids).</summary>
public enum TrayCommand
{
    PauseResume = 1,
    HideShow = 2,
    Feed = 3,
    Settings = 4,
    RestoreIcons = 5,
    DebugOverlay = 6,
    Quit = 7,
    // Toys (0.3.0).
    ThrowBall = 8,
    LaserPointer = 9,
    GiveTreat = 10,
    PutToysAway = 11,
    // 0.3.1.
    ToggleSound = 12,
    RestartToUpdate = 13,
}

/// <summary>
/// What the tray menu shows. The toy fields (0.3.0) default to "no toy out": <paramref name="LaserOn"/> checks the laser item,
/// <paramref name="TreatsFull"/> disables and relabels "Give a treat" once the hourly allowance is used up.
/// </summary>
public readonly record struct TrayMenuState(bool Paused, bool Concealed, bool BowlHasFood, bool DebugChecked, bool IncludeDebug,
    bool LaserOn = false, bool TreatsFull = false, bool SoundOn = false, bool UpdateReady = false);

public sealed record TrayMenuItem(TrayCommand? Command, string Label, bool Enabled, bool Checked, bool IsSeparator);

/// <summary>Pure tray menu content (D-23, D-06, D-07; toys 0.3.0).</summary>
public static class TrayMenuModel
{
    public const string GiveTreatLabel = "Give a &treat";
    public const string GiveTreatFullLabel = "Give a &treat (full for now)";

    public static IReadOnlyList<TrayMenuItem> Build(TrayMenuState state)
    {
        var items = new List<TrayMenuItem>
        {
            Item(TrayCommand.PauseResume, state.Paused ? "&Resume" : "&Pause"),
            Item(TrayCommand.HideShow, state.Concealed ? "Sho&w pet" : "&Hide pet"),
            Item(TrayCommand.Feed, "&Feed the pet", enabled: !state.BowlHasFood),
            Separator(),
            Item(TrayCommand.ThrowBall, "Throw a &ball"),
            Item(TrayCommand.LaserPointer, "&Laser pointer", isChecked: state.LaserOn),
            Item(TrayCommand.GiveTreat, state.TreatsFull ? GiveTreatFullLabel : GiveTreatLabel, enabled: !state.TreatsFull),
            Item(TrayCommand.PutToysAway, "Put toys &away"),
            Separator(),
            Item(TrayCommand.ToggleSound, "Play sou&nds", isChecked: state.SoundOn),
            Item(TrayCommand.Settings, "&Settings..."),
            Item(TrayCommand.RestoreIcons, "Restore my &icons"),
            Separator(),
        };
        if (state.IncludeDebug)
        {
            items.Add(Item(TrayCommand.DebugOverlay, "&Debug overlay", isChecked: state.DebugChecked));
        }
        if (state.UpdateReady) items.Add(Item(TrayCommand.RestartToUpdate, "Restart to &update"));
        items.Add(Item(TrayCommand.Quit, "&Quit"));
        return items;
    }

    /// <summary>Returns the character following the '&amp;' in a label, or null.</summary>
    public static char? Mnemonic(string label)
    {
        if (label is null) return null;
        var i = label.IndexOf('&');
        if (i < 0 || i + 1 >= label.Length) return null;
        return char.ToUpperInvariant(label[i + 1]);
    }

    private static TrayMenuItem Item(TrayCommand c, string label, bool enabled = true, bool isChecked = false)
        => new(c, label, enabled, isChecked, false);

    private static TrayMenuItem Separator() => new(null, string.Empty, false, false, true);
}

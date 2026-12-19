namespace DesktopPet.Core.Settings;

public sealed record BuiltInSkin(string Name, string Folder, string DisplayName);

/// <summary>
/// Extra pet types shipped with the app (hamster, dog, gecko, goose) next to the default cat. They are stored in settings and pets.json
/// like a user skin, under a reserved name with a ':' ("builtin:hamster"). A ':' can never appear in a user skin folder
/// name (the allowlist is [a-z0-9_-] and Windows forbids it in file names), so a user skin can never shadow or collide
/// with a built-in. The packs are read in place from the install folder; nothing is copied to the user's skins folder.
/// The default cat stays the empty skin (null / "").
/// </summary>
public static class BuiltInSkins
{
    public const string Prefix = "builtin:";

    /// <summary>0.3.1: an added pet that is the default cat (an empty skin would mean "same as pet 0" in pets.json).</summary>
    public const string Cat = "builtin:cat";

    public static readonly IReadOnlyList<BuiltInSkin> All =
    [
        new("builtin:hamster", "builtin-pack-hamster", "Hamster"),
        new("builtin:dog", "builtin-pack-dog", "Dog"),
        new("builtin:gecko", "builtin-pack-gecko", "Gecko"),
        new("builtin:goose", "builtin-pack-goose", "Goose"),
        new("builtin:pig", "builtin-pack-pig", "Pig"),
        new("builtin:elephant", "builtin-pack-elephant", "Elephant"),
        new("builtin:turtle", "builtin-pack-turtle", "Turtle"),
        new("builtin:duck", "builtin-pack-duck", "Duck"),
        new("builtin:rabbit", "builtin-pack-rabbit", "Rabbit"),
        new("builtin:frog", "builtin-pack-frog", "Frog"),
        new("builtin:penguin", "builtin-pack-penguin", "Penguin"),
        new("builtin:owl", "builtin-pack-owl", "Owl"),
        new("builtin:fox", "builtin-pack-fox", "Fox"),
        new("builtin:redpanda", "builtin-pack-redpanda", "Red panda"),
        new("builtin:panda", "builtin-pack-panda", "Panda"),
        new("builtin:monkey", "builtin-pack-monkey", "Monkey"),
        new("builtin:capybara", "builtin-pack-capybara", "Capybara"),
        new("builtin:hedgehog", "builtin-pack-hedgehog", "Hedgehog"),
        new("builtin:sheep", "builtin-pack-sheep", "Sheep"),
        new("builtin:otter", "builtin-pack-otter", "Otter"),
        new("builtin:axolotl", "builtin-pack-axolotl", "Axolotl"),
        new("builtin:dragon", "builtin-pack-dragon", "Baby dragon"),
        new("builtin:snake", "builtin-pack-snake", "Snake"),
    ];

    /// <summary>The folder that holds the shipped packs (the app's own assets folder).</summary>
    public static string AssetsRoot => Path.Combine(AppContext.BaseDirectory, "assets");

    public static bool IsBuiltIn(string? name) => name is not null && All.Any(b => string.Equals(b.Name, name, StringComparison.Ordinal));

    public static BuiltInSkin? Find(string? name) => All.FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.Ordinal));

    /// <summary>Path of a built-in skin's pack folder under <paramref name="assetsRoot"/>; false for any other name.</summary>
    public static bool TryResolve(string? name, string assetsRoot, out string fullPath)
    {
        fullPath = "";
        if (Find(name) is not { } b || string.IsNullOrWhiteSpace(assetsRoot)) return false;
        fullPath = Path.GetFullPath(Path.Combine(assetsRoot, b.Folder));
        return true;
    }
}

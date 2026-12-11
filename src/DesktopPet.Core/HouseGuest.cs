namespace DesktopPet.Core;

/// <summary>Which head the house shows in its doorway while a pet sleeps inside. Other = a skin pack: no head, only the Zz.</summary>
public enum HouseGuest { Cat, Hamster, Dog, Gecko, Goose, Other }

public static class HouseGuests
{
    /// <summary>Maps a pet's skin name to its doorway head: empty is the built-in cat; unknown names (user skins) are Other.</summary>
    public static HouseGuest ForSkin(string? skin) => skin switch
    {
        null or "" => HouseGuest.Cat,
        "builtin:hamster" => HouseGuest.Hamster,
        "builtin:dog" => HouseGuest.Dog,
        "builtin:gecko" => HouseGuest.Gecko,
        "builtin:goose" => HouseGuest.Goose,
        _ => HouseGuest.Other,
    };
}

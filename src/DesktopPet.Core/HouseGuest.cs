namespace DesktopPet.Core;

/// <summary>Which head the house shows in its doorway while a pet sleeps inside. Other = a skin pack: no head, only the Zz.</summary>
public enum HouseGuest { Cat, Hamster, Dog, Gecko, Goose, Pig, Elephant, Turtle, Duck, Rabbit, Frog, Penguin, Owl, Fox, RedPanda, Panda, Monkey, Capybara, Hedgehog, Sheep, Otter, Axolotl, Dragon, Snake, Other }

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
        "builtin:pig" => HouseGuest.Pig,
        "builtin:elephant" => HouseGuest.Elephant,
        "builtin:turtle" => HouseGuest.Turtle,
        "builtin:duck" => HouseGuest.Duck,
        "builtin:rabbit" => HouseGuest.Rabbit,
        "builtin:frog" => HouseGuest.Frog,
        "builtin:penguin" => HouseGuest.Penguin,
        "builtin:owl" => HouseGuest.Owl,
        "builtin:fox" => HouseGuest.Fox,
        "builtin:redpanda" => HouseGuest.RedPanda,
        "builtin:panda" => HouseGuest.Panda,
        "builtin:monkey" => HouseGuest.Monkey,
        "builtin:capybara" => HouseGuest.Capybara,
        "builtin:hedgehog" => HouseGuest.Hedgehog,
        "builtin:sheep" => HouseGuest.Sheep,
        "builtin:otter" => HouseGuest.Otter,
        "builtin:axolotl" => HouseGuest.Axolotl,
        "builtin:dragon" => HouseGuest.Dragon,
        "builtin:snake" => HouseGuest.Snake,
        _ => HouseGuest.Other,
    };
}

namespace DesktopPet.Core.Settings;

/// <summary>One voice per built-in species. Silent = a skin pack: no vocal sounds, only the plain effect sounds.</summary>
public enum PetVoice { Silent, Cat, Hamster, Dog, Gecko, Goose, Pig, Elephant, Turtle, Duck, Rabbit, Frog, Penguin, Owl, Fox, RedPanda, Panda, Monkey, Capybara, Hedgehog, Sheep, Otter, Axolotl, Dragon, Snake }

/// <summary>Something happened that may make a sound. Eat and the bubble blip keep their original tones.</summary>
public enum SoundCue
{
    Petting,
    PickUp,
    Land,
    LandHard,
    Welcome,
    PrankGrab,
    ChaseCatch,
    Snore,
    IdleCall,
    Happy,
}

/// <summary>
/// Species to voice and (voice, cue) to sound. Pure. Kept separate from HouseGuests on purpose: the sound code names
/// "builtin:goose" itself so it works whether or not the doorway-head mapping knows the goose yet.
/// </summary>
public static class PetVoices
{
    /// <summary>A soft landing below this impact speed (art px/s) makes no sound (little hops and steps stay quiet).</summary>
    public const double LandSoundMinArtPxPerS = 350.0;

    public static PetVoice ForSkin(string? skin) => skin switch
    {
        null or "" => PetVoice.Cat,
        "builtin:hamster" => PetVoice.Hamster,
        "builtin:dog" => PetVoice.Dog,
        "builtin:gecko" => PetVoice.Gecko,
        "builtin:goose" => PetVoice.Goose,
        "builtin:pig" => PetVoice.Pig,
        "builtin:elephant" => PetVoice.Elephant,
        "builtin:turtle" => PetVoice.Turtle,
        "builtin:duck" => PetVoice.Duck,
        "builtin:rabbit" => PetVoice.Rabbit,
        "builtin:frog" => PetVoice.Frog,
        "builtin:penguin" => PetVoice.Penguin,
        "builtin:owl" => PetVoice.Owl,
        "builtin:fox" => PetVoice.Fox,
        "builtin:redpanda" => PetVoice.RedPanda,
        "builtin:panda" => PetVoice.Panda,
        "builtin:monkey" => PetVoice.Monkey,
        "builtin:capybara" => PetVoice.Capybara,
        "builtin:hedgehog" => PetVoice.Hedgehog,
        "builtin:sheep" => PetVoice.Sheep,
        "builtin:otter" => PetVoice.Otter,
        "builtin:axolotl" => PetVoice.Axolotl,
        "builtin:dragon" => PetVoice.Dragon,
        "builtin:snake" => PetVoice.Snake,
        _ => PetVoice.Silent,
    };

    /// <summary>The landing cue for an impact speed, or null for a landing too soft to hear (or a non-finite speed).</summary>
    public static SoundCue? ForLanding(double impactArtPxPerS, double hardArtPxPerS)
    {
        if (!double.IsFinite(impactArtPxPerS) || impactArtPxPerS < LandSoundMinArtPxPerS) return null;
        return impactArtPxPerS >= hardArtPxPerS ? SoundCue.LandHard : SoundCue.Land;
    }

    /// <summary>
    /// The sound of one press of "Test sound": the greeting of each voiced pet that is out, in turn. With none (nothing
    /// out, or only skin packs) the first pet's greeting, and the cat's when that pet is a skin pack too.
    /// </summary>
    /// <param name="press">How many presses came before this one.</param>
    public static ToneKind TestGreeting(IEnumerable<PetVoice> petsOut, PetVoice firstPet, int press)
    {
        var voiced = petsOut.Where(v => v != PetVoice.Silent).ToArray();
        var voice = voiced.Length > 0 ? voiced[(int)((uint)press % (uint)voiced.Length)] : firstPet;
        return Sound(voice, SoundCue.Welcome) ?? ToneKind.MeowGreet;
    }

    /// <summary>The sound for a cue in a voice, or null when that voice stays silent for it.</summary>
    public static ToneKind? Sound(PetVoice voice, SoundCue cue)
    {
        switch (cue)
        {
            // Plain effect sounds: every pet, skin packs included.
            case SoundCue.Land: return ToneKind.Thud;
            case SoundCue.LandHard: return ToneKind.ThudHard;
            case SoundCue.PrankGrab: return ToneKind.Grab;
            case SoundCue.ChaseCatch: return ToneKind.Catch;
            case SoundCue.Petting:
                return voice switch
                {
                    PetVoice.Cat => ToneKind.Purr,
                    PetVoice.Goose => ToneKind.Honk,
                    _ => ToneKind.Petting, // the original petting tone, skin packs included
                };
        }
        if (voice == PetVoice.Silent) return null; // skin packs have no voice
        return cue switch
        {
            SoundCue.PickUp => ToneKind.PickUp,
            SoundCue.Snore => ToneKind.Snore,
            SoundCue.Welcome => voice switch
            {
                PetVoice.Cat => ToneKind.MeowGreet,
                PetVoice.Hamster => ToneKind.SqueakGreet,
                PetVoice.Dog => ToneKind.WoofGreet,
                PetVoice.Gecko => ToneKind.ChirpGreet,
                PetVoice.Goose => ToneKind.HonkGreet,
                PetVoice.Pig => ToneKind.PigGreet,
                PetVoice.Elephant => ToneKind.ElephantGreet,
                PetVoice.Turtle => ToneKind.TurtleGreet,
                PetVoice.Duck => ToneKind.DuckGreet,
                PetVoice.Rabbit => ToneKind.RabbitGreet,
                PetVoice.Frog => ToneKind.FrogGreet,
                PetVoice.Penguin => ToneKind.PenguinGreet,
                PetVoice.Owl => ToneKind.OwlGreet,
                PetVoice.Fox => ToneKind.FoxGreet,
                PetVoice.RedPanda => ToneKind.RedPandaGreet,
                PetVoice.Panda => ToneKind.PandaGreet,
                PetVoice.Monkey => ToneKind.MonkeyGreet,
                PetVoice.Capybara => ToneKind.CapybaraGreet,
                PetVoice.Hedgehog => ToneKind.HedgehogGreet,
                PetVoice.Sheep => ToneKind.SheepGreet,
                PetVoice.Otter => ToneKind.OtterGreet,
                PetVoice.Axolotl => ToneKind.AxolotlGreet,
                PetVoice.Dragon => ToneKind.DragonGreet,
                PetVoice.Snake => ToneKind.SnakeGreet,
                _ => ToneKind.HonkGreet,
            },
            SoundCue.IdleCall => Call(voice),
            SoundCue.Happy => voice == PetVoice.Goose ? ToneKind.Honk : null, // the goose honks on its happy/excited emote
            _ => null,
        };
    }

    private static ToneKind Call(PetVoice voice) => voice switch
    {
        PetVoice.Cat => ToneKind.Meow,
        PetVoice.Hamster => ToneKind.Squeak,
        PetVoice.Dog => ToneKind.Woof,
        PetVoice.Gecko => ToneKind.Chirp,
        PetVoice.Goose => ToneKind.Honk,
        PetVoice.Pig => ToneKind.PigCall,
        PetVoice.Elephant => ToneKind.ElephantCall,
        PetVoice.Turtle => ToneKind.TurtleCall,
        PetVoice.Duck => ToneKind.DuckCall,
        PetVoice.Rabbit => ToneKind.RabbitCall,
        PetVoice.Frog => ToneKind.FrogCall,
        PetVoice.Penguin => ToneKind.PenguinCall,
        PetVoice.Owl => ToneKind.OwlCall,
        PetVoice.Fox => ToneKind.FoxCall,
        PetVoice.RedPanda => ToneKind.RedPandaCall,
        PetVoice.Panda => ToneKind.PandaCall,
        PetVoice.Monkey => ToneKind.MonkeyCall,
        PetVoice.Capybara => ToneKind.CapybaraCall,
        PetVoice.Hedgehog => ToneKind.HedgehogCall,
        PetVoice.Sheep => ToneKind.SheepCall,
        PetVoice.Otter => ToneKind.OtterCall,
        PetVoice.Axolotl => ToneKind.AxolotlCall,
        PetVoice.Dragon => ToneKind.DragonCall,
        PetVoice.Snake => ToneKind.SnakeCall,
        _ => ToneKind.Honk,
    };
}

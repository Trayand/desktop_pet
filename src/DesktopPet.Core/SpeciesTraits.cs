namespace DesktopPet.Core;

/// <summary>
/// 0.4.0: how a species moves. Speed scales every walk and run; the other values scale how often the pet picks that
/// behaviour on its own (0 = never). JumpHeight multiplies how high a jump goes (ADR 0027). The five older species keep the neutral values. Fly > 0 means the species can fly (ADR 0023).
/// </summary>
public readonly record struct SpeciesTraits(double Speed = 1, double Run = 1, double Sit = 1, double Sleep = 1,
    double Jump = 1, double Climb = 1, double Fly = 0, double JumpHeight = 1, double WindowClimb = 0)
{
    public static SpeciesTraits Neutral { get; } = new(Speed: 1);

    /// <summary><paramref name="hour"/> is the local hour: the owl sleeps by day and wakes at night.</summary>
    public static SpeciesTraits For(HouseGuest species, int hour) => species switch
    {
        HouseGuest.Cat => new(WindowClimb: 1),
        HouseGuest.Gecko => new(WindowClimb: 1),
        HouseGuest.Pig => new(Speed: 0.85, Run: 0.6, Sleep: 1.6, Jump: 0.4, Climb: 0),
        HouseGuest.Elephant => new(Speed: 0.7, Run: 0.4, Jump: 0, Climb: 0),
        HouseGuest.Turtle => new(Speed: 0.6, Run: 0, Sit: 2.5, Sleep: 1.5, Jump: 0, Climb: 0),
        HouseGuest.Duck => new(Speed: 0.8, Run: 0.8, Jump: 0.6, Climb: 0, Fly: 0.7),
        HouseGuest.Rabbit => new(Speed: 1.25, Run: 1.6, Sleep: 0.8, Jump: 3, Climb: 0, JumpHeight: 1.6),
        HouseGuest.Frog => new(Speed: 0.75, Run: 0.5, Sit: 2.5, Jump: 4, Climb: 0.5, JumpHeight: 1.8),
        HouseGuest.Penguin => new(Speed: 0.7, Run: 1.4, Jump: 0.4, Climb: 0),
        HouseGuest.Owl => new(Speed: 0.9, Run: 0.5, Sit: 2, Sleep: hour is >= 8 and < 18 ? 3 : 0.2, Jump: 1.5, Climb: 1.5, Fly: 1),
        HouseGuest.Fox => new(Speed: 1.3, Run: 2, Sit: 0.8, Sleep: 0.8, Jump: 2.5, Climb: 0.3, JumpHeight: 1.4),
        HouseGuest.RedPanda => new(Speed: 0.85, Run: 0.6, Sit: 1.3, Sleep: 1.5, Climb: 3, WindowClimb: 0.8),
        HouseGuest.Panda => new(Speed: 0.65, Run: 0.3, Sit: 3, Sleep: 2, Jump: 0.3, Climb: 0.5),
        HouseGuest.Monkey => new(Speed: 1.15, Run: 1.3, Sit: 0.7, Sleep: 0.6, Jump: 3.5, Climb: 4, WindowClimb: 1),
        HouseGuest.Capybara => new(Speed: 0.7, Run: 0.2, Sit: 4, Sleep: 1.4, Jump: 0.2, Climb: 0),
        HouseGuest.Hedgehog => new(Speed: 1.2, Run: 1.8, Sit: 1.6, Sleep: 1.2, Jump: 0.2, Climb: 0),
        HouseGuest.Sheep => new(Speed: 0.75, Run: 0.3, Sit: 1.5, Jump: 1.6, Climb: 0),
        HouseGuest.Otter => new(Speed: 1.1, Run: 2.2, Sit: 0.6, Sleep: 0.8, Jump: 2, Climb: 0.2),
        HouseGuest.Axolotl => new(Speed: 0.6, Run: 0, Sit: 4.5, Sleep: 1.2, Jump: 0.2, Climb: 0),
        HouseGuest.Dragon => new(Speed: 0.95, Run: 0.8, Sit: 1.2, Sleep: 1.8, Jump: 2.5, Climb: 2.5, Fly: 1),
        HouseGuest.Snake => new(Speed: 0.8, Run: 0.6, Sit: 1.6, Sleep: 1.4, Jump: 0.3, Climb: 1.5, WindowClimb: 0.6),
        HouseGuest.Goose => new(Fly: 0.7),
        _ => Neutral,
    };
}

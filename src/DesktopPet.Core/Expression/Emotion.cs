namespace DesktopPet.Core.Expression;

/// <summary>
/// The pet's emotion (D-00b). Neutral is an internal baseline (D-01): the default and the result when no trigger is active.
/// It is never shown to the owner under any name.
/// </summary>
public enum Emotion
{
    Neutral,
    Happy,
    Sad,
    Sleepy,
    Excited,
    Grumpy,
    Scared,
    Curious,
    Lonely,
}

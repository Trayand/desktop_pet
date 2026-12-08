namespace DesktopPet.Core.Packs;

/// <summary>D-06: art faces right by default; a pack with facesLeft=true is drawn mirrored for rightward travel.</summary>
public static class Facing
{
    public static bool NeedsMirror(bool movingLeft, bool packFacesLeft) => movingLeft != packFacesLeft;

    public static bool IsMovingLeft(PxPoint from, PxPoint to, bool previous) =>
        to.X < from.X ? true : to.X > from.X ? false : previous;
}

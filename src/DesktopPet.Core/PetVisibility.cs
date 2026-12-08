namespace DesktopPet.Core;

[Flags]
public enum HideReason { None = 0, Panic = 1, UserHide = 2, Fullscreen = 4 }

public enum VisibilityTransition { None, Hide, Show }

/// <summary>
/// Single pure predicate over independent hide reasons (D-21). Panic is an idempotent latch that fullscreen
/// exit can never clear (D-03/D-04); only ClearConcealment (explicit Show pet) clears Panic and UserHide.
/// Fullscreen is mirrored from the per-monitor fullscreen logic and is the only reason that path may set or clear.
/// Sleep is passed to CanShowWindow, not stored, because WakePet owns sleep. No persistence, clock or events.
/// </summary>
public sealed class PetVisibility
{
    public HideReason Reasons { get; private set; }

    public bool IsHidden => Reasons != HideReason.None;

    public bool IsConcealed => (Reasons & (HideReason.Panic | HideReason.UserHide)) != 0;

    public bool IsPanicLatched => (Reasons & HideReason.Panic) != 0;

    public VisibilityTransition Set(HideReason single, bool on)
    {
        if (single != HideReason.Panic && single != HideReason.UserHide && single != HideReason.Fullscreen)
            throw new ArgumentException("Exactly one hide reason is required.", nameof(single));
        bool before = IsHidden;
        Reasons = on ? Reasons | single : Reasons & ~single;
        return Transition(before);
    }

    public VisibilityTransition ClearConcealment()
    {
        bool before = IsHidden;
        Reasons &= ~(HideReason.Panic | HideReason.UserHide);
        return Transition(before);
    }

    public bool CanShowWindow(bool sleeping) => !sleeping && !IsHidden;

    private VisibilityTransition Transition(bool before) =>
        before == IsHidden ? VisibilityTransition.None
        : IsHidden ? VisibilityTransition.Hide : VisibilityTransition.Show;
}

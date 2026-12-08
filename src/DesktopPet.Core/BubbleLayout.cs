namespace DesktopPet.Core;

public enum QuitChoice { None, Bye, Stay }

public readonly record struct BubblePlacement(PxPoint TopLeft, bool Below);

public readonly record struct QuitRegions(PxRect Bye, PxRect Stay);

/// <summary>Pure bubble placement and quit-prompt hit math. Callers pass already-scaled pixel sizes (R4).</summary>
public static class BubbleLayout
{
    public const int GapPx = 4;

    public static BubblePlacement Place(PxRect petRect, PxRect workArea, int bubbleW, int bubbleH)
    {
        var x = petRect.Center.X - bubbleW / 2;
        // Clamp right first, then left, so an oversize bubble pins to the work-area left edge.
        if (x + bubbleW > workArea.Right) x = workArea.Right - bubbleW;
        if (x < workArea.Left) x = workArea.Left;

        var y = petRect.Top - bubbleH - GapPx;
        var below = false;
        if (y < workArea.Top)
        {
            below = true;
            y = petRect.Bottom + GapPx;
        }
        return new BubblePlacement(new PxPoint(x, y), below);
    }

    public static QuitRegions QuitRegions(int width, int height)
    {
        var rowTop = height - (int)Math.Round(height * 0.4);
        var pad = Math.Max(2, width / 20);
        var mid = width / 2;
        var top = rowTop + 2;
        var bottom = Math.Max(top + 1, height - 2);
        var bye = new PxRect(pad, top, Math.Max(pad + 1, mid - pad / 2), bottom);
        var stay = new PxRect(Math.Min(width - 1, mid + pad / 2), top, Math.Max(mid + pad / 2 + 1, width - pad), bottom);
        return new QuitRegions(bye, stay);
    }

    public static QuitChoice HitTest(QuitRegions r, int x, int y)
    {
        var p = new PxPoint(x, y);
        if (r.Bye.Contains(p)) return QuitChoice.Bye;
        if (r.Stay.Contains(p)) return QuitChoice.Stay;
        return QuitChoice.None;
    }
}

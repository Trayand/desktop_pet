namespace DesktopPet.Core;

public readonly record struct DragUpdate(bool IsDragging, bool JustStarted, PxPoint TopLeft);
public readonly record struct DragRelease(bool WasDrag, PxPoint TopLeft);

/// <summary>D-16: a press becomes a drag after 4 physical px (Euclidean) of motion; the grab offset is never re-centered.</summary>
public sealed class DragTracker
{
    public const int ThresholdPx = 4;

    private PxPoint _downCursor;
    private PxPoint _downTopLeft;
    private double _offX, _offY; // cursor-to-window offset; scaled by Rescale when the pet changes size
    private bool _dragging;

    public bool IsPressed { get; private set; }

    public void Down(PxPoint cursor, PxPoint windowTopLeft)
    {
        IsPressed = true;
        _dragging = false;
        _downCursor = cursor;
        _downTopLeft = windowTopLeft;
        _offX = cursor.X - windowTopLeft.X;
        _offY = cursor.Y - windowTopLeft.Y;
    }

    /// <summary>Scales the cursor-to-window offset so the cursor stays on the same art pixel after the pet is resized.</summary>
    public void Rescale(double ratio)
    {
        _offX *= ratio;
        _offY *= ratio;
    }

    /// <summary>Where the window top-left would be for this cursor if the offset were scaled by ratio. Does not commit.</summary>
    public PxPoint Preview(PxPoint cursor, double ratio) => At(cursor, _offX * ratio, _offY * ratio);

    public DragUpdate Move(PxPoint cursor)
    {
        if (!IsPressed) return new DragUpdate(false, false, default);

        var justStarted = false;
        if (!_dragging)
        {
            long dx = cursor.X - _downCursor.X, dy = cursor.Y - _downCursor.Y;
            if (dx * dx + dy * dy >= (long)ThresholdPx * ThresholdPx)
            {
                _dragging = true;
                justStarted = true;
            }
        }
        return new DragUpdate(_dragging, justStarted, _dragging ? Follow(cursor) : _downTopLeft);
    }

    public DragRelease Up(PxPoint cursor)
    {
        var was = _dragging;
        var tl = was ? Follow(cursor) : _downTopLeft;
        IsPressed = false;
        _dragging = false;
        return new DragRelease(was, tl);
    }

    private PxPoint Follow(PxPoint cursor) => At(cursor, _offX, _offY);

    private static PxPoint At(PxPoint cursor, double offX, double offY) =>
        new(cursor.X - (int)Math.Round(offX, MidpointRounding.AwayFromZero), cursor.Y - (int)Math.Round(offY, MidpointRounding.AwayFromZero));
}

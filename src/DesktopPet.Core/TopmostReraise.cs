namespace DesktopPet.Core;

/// <summary>
/// One-shot topmost re-raise decision and 250 ms debounce (D-05). Pure and time-injected; it only decides,
/// the controller performs the single SetWindowPos. First schedule wins until taken; no loop, no pin.
/// </summary>
public sealed class TopmostReraise
{
    public static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(250);

    private TimeSpan? _due;

    /// <summary>True when a windowed topmost foreground app overlaps the pet and the pet is shown and not pressed.</summary>
    public static bool ShouldSchedule(WindowFacts? foreground, PxRect petRect, bool hidden, bool pressed)
    {
        if (hidden || pressed || foreground is not { } f || !f.Topmost) return false;
        var a = f.Frame;
        return a.Left < petRect.Right && petRect.Left < a.Right
            && a.Top < petRect.Bottom && petRect.Top < a.Bottom;
    }

    public void Schedule(TimeSpan now) => _due ??= now + Debounce;

    public TimeSpan? UntilDue(TimeSpan now) =>
        _due is { } d ? (d - now > TimeSpan.Zero ? d - now : TimeSpan.Zero) : null;

    public bool TakeDue(TimeSpan now)
    {
        if (_due is { } d && now >= d)
        {
            _due = null;
            return true;
        }
        return false;
    }

    public void Clear() => _due = null;
}

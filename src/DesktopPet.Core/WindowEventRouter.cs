namespace DesktopPet.Core;

[Flags]
public enum WindowSignal
{
    None = 0,
    Dirty = 1,
    Foreground = 2,
    MinimizeStart = 4,
    WindowsReturned = 8,
    RiddenMoved = 16,
    OtherMoved = 32,
    DesktopSwitch = 64,
    Destroyed = 128,
}

/// <summary>
/// Maps a WinEvent to signal flags (D-10). The hwnd is only compared with the ridden id; real state is always
/// re-read by enumeration, so a forged event can only cause a re-read (T-04-04).
/// </summary>
public static class WindowEventRouter
{
    public static WindowSignal Route(uint eventId, long hwnd, long? riddenHwnd) => eventId switch
    {
        WinEventIds.SystemForeground => WindowSignal.Foreground | WindowSignal.Dirty,
        WinEventIds.SystemMoveSizeEnd => WindowSignal.Dirty,
        WinEventIds.SystemMinimizeStart => WindowSignal.MinimizeStart | WindowSignal.Dirty,
        WinEventIds.SystemMinimizeEnd => WindowSignal.WindowsReturned | WindowSignal.Dirty,
        WinEventIds.ObjectDestroy => WindowSignal.Dirty | WindowSignal.Destroyed,
        WinEventIds.ObjectHide
            or WinEventIds.ObjectCloaked or WinEventIds.ObjectUncloaked => WindowSignal.Dirty,
        WinEventIds.ObjectShow => WindowSignal.WindowsReturned | WindowSignal.Dirty,
        WinEventIds.SystemDesktopSwitch => WindowSignal.DesktopSwitch | WindowSignal.Foreground | WindowSignal.Dirty,
        WinEventIds.ObjectLocationChange =>
            riddenHwnd is { } r && r == hwnd ? WindowSignal.RiddenMoved : WindowSignal.OtherMoved,
        _ => WindowSignal.None,
    };
}

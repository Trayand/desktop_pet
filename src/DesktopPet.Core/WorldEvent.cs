namespace DesktopPet.Core;

/// <summary>OS conditions the world must react to (D-28, PR-28). Raised by the platform window, consumed by the app.</summary>
public enum WorldEvent
{
    PowerSuspend,
    PowerResume,
    SessionLock,
    SessionUnlock,
    DisplayChange,
    DpiChange,
    WorkAreaChange,
    TaskbarCreated,
    DisplayOff,
    DisplayOn,
    WindowsChanged,
    ForegroundChanged,
}

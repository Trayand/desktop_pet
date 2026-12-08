namespace DesktopPet.Core;

/// <summary>Documented WinEvent ids (EVENT_SYSTEM_*, EVENT_OBJECT_*) shared by the router and the platform hooks.</summary>
public static class WinEventIds
{
    public const uint SystemForeground = 0x0003;
    public const uint SystemMoveSizeStart = 0x000A;
    public const uint SystemMoveSizeEnd = 0x000B;
    public const uint SystemMinimizeStart = 0x0016;
    public const uint SystemMinimizeEnd = 0x0017;
    public const uint SystemDesktopSwitch = 0x0020;
    public const uint ObjectDestroy = 0x8001;
    public const uint ObjectShow = 0x8002;
    public const uint ObjectHide = 0x8003;
    public const uint ObjectLocationChange = 0x800B;
    public const uint ObjectCloaked = 0x8017;
    public const uint ObjectUncloaked = 0x8018;
}

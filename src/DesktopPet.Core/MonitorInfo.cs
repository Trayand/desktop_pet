namespace DesktopPet.Core;

/// <summary>One display in physical virtual-screen pixels.</summary>
public sealed record MonitorInfo(int Index, PxRect Bounds, PxRect WorkArea, int Dpi, bool IsPrimary);

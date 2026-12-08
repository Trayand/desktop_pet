namespace DesktopPet.Core;

/// <summary>Snapshot for the debug overlay (plan 04). Raised only while diagnostics are enabled.</summary>
public sealed record PetDiagnostics(
    double Fps, double FrameMs, MonitorInfo Monitor, double Scale,
    PxPoint Position, LoopMode Mode, PxRect WindowRect, PxRect OpaqueRect);

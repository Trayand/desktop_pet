namespace DesktopPet.Core;

/// <summary>Feet-centre target of a placed prop (house or bowl); SurfaceId is the window-top id it rests on, null for a work-area floor.</summary>
public readonly record struct PropTarget(double Cx, double FeetY, long? SurfaceId);

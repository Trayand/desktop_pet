using DesktopPet.Core.Persistence;
using DesktopPet.Core.Prank;

namespace DesktopPet.Core.Settings;

/// <summary>Result of a toggle request: whether the UI must show the consent modal, and the settings to keep.</summary>
public readonly record struct ToggleStep(bool NeedsConsent, AppSettingsFile Settings);

/// <summary>
/// Pure first-enable decision logic (D-06). The acknowledgement is stored only by an explicit "Turn on".
/// <c>verified</c>/<c>implemented</c> default to the real inert predicates and exist only as test seams.
/// </summary>
public static class PrankToggleFlow
{
    public static bool IsToggleEnabled(PrankKind kind, Func<PrankKind, bool>? verified = null, Func<PrankKind, bool>? implemented = null) =>
        (implemented ?? PrankGate.IsImplemented)(kind) && (verified ?? PrankVerification.IsVerified)(kind);

    public static ToggleStep Begin(
        AppSettingsFile settings, PrankKind kind, bool wantOn,
        Func<PrankKind, bool>? verified = null, Func<PrankKind, bool>? implemented = null)
    {
        var p = settings.Pranks ?? new PrankSettings();
        if (!wantOn) return new ToggleStep(false, settings with { Pranks = With(p, kind, flag: false, ack: null) });
        if (!IsToggleEnabled(kind, verified, implemented)) return new ToggleStep(false, settings);
        if (!Ack(p, kind)) return new ToggleStep(true, settings);
        return new ToggleStep(false, settings with { Pranks = With(p, kind, flag: true, ack: null) });
    }

    public static AppSettingsFile CompleteConsent(
        AppSettingsFile settings, PrankKind kind, bool turnOn,
        Func<PrankKind, bool>? verified = null, Func<PrankKind, bool>? implemented = null)
    {
        if (!turnOn || !IsToggleEnabled(kind, verified, implemented)) return settings;
        var p = settings.Pranks ?? new PrankSettings();
        return settings with { Pranks = With(p, kind, flag: true, ack: true) };
    }

    private static bool Ack(PrankSettings p, PrankKind kind) => kind switch
    {
        PrankKind.Icons => p.IconsAck,
        PrankKind.Cursor => p.CursorAck,
        _ => p.WindowsAck,
    };

    private static PrankSettings With(PrankSettings p, PrankKind kind, bool flag, bool? ack) => kind switch
    {
        PrankKind.Icons => p with { Icons = flag, IconsAck = ack ?? p.IconsAck },
        PrankKind.Cursor => p with { Cursor = flag, CursorAck = ack ?? p.CursorAck },
        _ => p with { Windows = flag, WindowsAck = ack ?? p.WindowsAck },
    };
}

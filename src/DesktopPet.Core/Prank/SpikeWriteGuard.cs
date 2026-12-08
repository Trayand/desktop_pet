namespace DesktopPet.Core.Prank;

public enum SpikeGuardReason { Ok, UserName, Consent, TooManyItems }

public sealed record SpikeGuardResult(bool Allowed, SpikeGuardReason Reason);

/// <summary>
/// D-16: the only door to the spike's write steps. Pure: inputs are parameters, no environment access.
/// Allowed only for a throwaway account whose name ends in _petspike, with the exact consent sentence,
/// and a desktop of at most MaxItems items.
/// </summary>
public static class SpikeWriteGuard
{
    public const string RequiredSuffix = "_petspike";
    public const string ConsentValue = "I-UNDERSTAND-THIS-MOVES-ICONS";
    public const int MaxItems = 50;

    public static SpikeGuardResult Check(string? userName, string? consentEnv, int itemCount)
    {
        if (string.IsNullOrEmpty(userName) || !userName.EndsWith(RequiredSuffix, StringComparison.OrdinalIgnoreCase))
            return new SpikeGuardResult(false, SpikeGuardReason.UserName);
        if (!string.Equals(consentEnv, ConsentValue, StringComparison.Ordinal))
            return new SpikeGuardResult(false, SpikeGuardReason.Consent);
        if (itemCount < 0 || itemCount > MaxItems)
            return new SpikeGuardResult(false, SpikeGuardReason.TooManyItems);
        return new SpikeGuardResult(true, SpikeGuardReason.Ok);
    }
}

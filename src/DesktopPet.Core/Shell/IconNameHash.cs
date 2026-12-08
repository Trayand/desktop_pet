using System.Security.Cryptography;
using System.Text;

namespace DesktopPet.Core.Shell;

/// <summary>
/// Stable icon identity: SHA-256 hex of the trimmed, upper-invariant name. This is data
/// minimisation only, not secrecy (D-17): names never leave the platform adapter.
/// </summary>
public static class IconNameHash
{
    public static string Compute(string? displayName)
    {
        var normalized = (displayName ?? string.Empty).Trim().ToUpperInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized))).ToLowerInvariant();
    }

    public static bool IsValid(string? value)
    {
        if (value is null || value.Length != 64) return false;
        foreach (var c in value)
        {
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
        }
        return true;
    }
}

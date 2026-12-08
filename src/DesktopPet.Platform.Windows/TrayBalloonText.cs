namespace DesktopPet.Platform.Windows;

/// <summary>
/// Bounds untrusted text (pack names, problem messages) for the fixed-size NOTIFYICONDATAW
/// szInfoTitle / szInfo buffers (T-02-14, T-02-15).
/// </summary>
public static class TrayBalloonText
{
    public const int TitleMax = 63;
    public const int TextMax = 255;

    /// <summary>Replaces control characters with spaces and truncates to at most <paramref name="max"/> chars.</summary>
    public static string Clamp(string? s, int max)
    {
        if (string.IsNullOrEmpty(s) || max <= 0) return "";
        var chars = s.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
            if (char.IsControl(chars[i])) chars[i] = ' ';
        if (chars.Length <= max) return new string(chars);
        var cut = max - 1;
        // Do not leave half a surrogate pair at the cut.
        if (cut > 0 && char.IsHighSurrogate(chars[cut - 1])) cut--;
        return new string(chars, 0, cut) + "…";
    }
}

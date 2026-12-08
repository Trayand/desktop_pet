using System.Text;

namespace DesktopPet.Core.Logging;

/// <summary>
/// Pure helpers that keep the local log safe to attach to a public bug report (D-23):
/// the Windows profile path is replaced by %USERPROFILE% and CR/LF in user-influenced
/// text cannot forge a second log line.
/// </summary>
public static class LogRedaction
{
    private const int MaxDepth = 8;
    private const string Placeholder = "%USERPROFILE%";

    public static string RedactProfilePath(string? text, string? profileDir)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (string.IsNullOrEmpty(profileDir)) return text;

        var dir = profileDir.TrimEnd('\\', '/');
        // A bare drive root ("C:") would match far too much.
        if (dir.Length <= 3) return text;

        return text.Replace(dir, Placeholder, StringComparison.OrdinalIgnoreCase);
    }

    public static string SanitizeInline(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (text.IndexOfAny(['\r', '\n']) < 0) return text;
        return text.Replace("\r", "\\r").Replace("\n", "\\n");
    }

    public static string FormatException(Exception ex, string? profileDir)
    {
        var sb = new StringBuilder();
        Append(sb, ex, profileDir, 0);
        return sb.ToString();
    }

    private static void Append(StringBuilder sb, Exception ex, string? profileDir, int depth)
    {
        if (depth > 0) sb.AppendLine().Append("---> ");

        var header = ex.GetType().FullName + ": " + SanitizeInline(ex.Message);
        sb.Append(RedactProfilePath(header, profileDir));

        if (!string.IsNullOrEmpty(ex.StackTrace))
            sb.AppendLine().Append(RedactProfilePath(ex.StackTrace, profileDir));

        if (depth + 1 > MaxDepth) return;

        if (ex is AggregateException agg)
        {
            foreach (var inner in agg.InnerExceptions)
                Append(sb, inner, profileDir, depth + 1);
        }
        else if (ex.InnerException is not null)
        {
            Append(sb, ex.InnerException, profileDir, depth + 1);
        }
    }
}

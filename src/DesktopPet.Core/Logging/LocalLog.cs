using System.Text;
using DesktopPet.Core.Persistence;

namespace DesktopPet.Core.Logging;

/// <summary>
/// Local rotating log. Every write has the profile path replaced by %USERPROFILE% and CR/LF
/// removed from user-influenced text (D-23). Native crashes (access violations, stack
/// overflow) are not logged and no minidumps are written (D-06).
/// </summary>
public sealed class LocalLog
{
    public const long MaxBytes = 1024 * 1024;
    public const string FileName = "desktoppet.log";

    private static readonly Lazy<LocalLog> DefaultInstance =
        new(() => new LocalLog(Path.Combine(AppPaths.DataRoot, "logs")));

    private readonly string _directory;
    private readonly string? _profileDirectory;
    private readonly object _gate = new();

    /// <param name="directory">Log directory.</param>
    /// <param name="profileDirectory">Profile folder to redact; null means the current user's profile.</param>
    public LocalLog(string directory, string? profileDirectory = null)
    {
        _directory = directory;
        _profileDirectory = profileDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    public static LocalLog Default => DefaultInstance.Value;

    public void Write(string level, string message, Exception? ex = null)
    {
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(_directory);
                var path = Path.Combine(_directory, FileName);
                Rotate(path);

                var sb = new StringBuilder();
                sb.Append(DateTime.UtcNow.ToString("o")).Append(' ').Append(level).Append(' ').Append(
                    LogRedaction.RedactProfilePath(LogRedaction.SanitizeInline(message), _profileDirectory));
                if (ex is not null)
                    sb.AppendLine().Append(LogRedaction.FormatException(ex, _profileDirectory));
                sb.AppendLine();
                File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Logging must never crash the caller.
        }
    }

    private static void Rotate(string path)
    {
        var info = new FileInfo(path);
        if (info.Exists && info.Length > MaxBytes)
            File.Move(path, path + ".1", overwrite: true);
    }
}

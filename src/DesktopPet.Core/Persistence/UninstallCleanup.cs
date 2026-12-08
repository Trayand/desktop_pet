namespace DesktopPet.Core.Persistence;

/// <summary>Outcome of <see cref="UninstallCleanup.Run"/>. Refused is non-null when nothing was touched.</summary>
public sealed record UninstallResult(int FilesDeleted, bool SkinsKept, bool RootRemoved, string? Refused);

/// <summary>
/// Single owner of what uninstall removes from the data root (D-01). File-only: no registry, no logging
/// (the caller logs before calling so a log write cannot recreate logs\), no network, no UI.
/// Deletes only allow-listed app-written names, keeps skins\ when it holds anything and any unknown user file,
/// never follows a reparse point, and skips locked files instead of throwing.
/// </summary>
public static class UninstallCleanup
{
    // Duplicated from PrankJournalStore.FileName (Platform.Windows, not referenceable from Core);
    // a source-scan test fails if the two drift.
    private const string PrankJournalFileName = "prank-journal.json";

    private static readonly string[] ExactNames = { "settings.json", "state.json", PrankJournalFileName };
    private const string LogsFolder = "logs";
    private const string SkinsFolder = "skins";

    /// <summary>A root is unsafe when empty, relative, a drive root, the user profile itself, or an ancestor of it.</summary>
    public static bool IsSafeRoot(string dataRoot, string userProfile)
    {
        if (string.IsNullOrWhiteSpace(dataRoot)) return false;
        try
        {
            if (!Path.IsPathRooted(dataRoot) || !Path.IsPathFullyQualified(dataRoot)) return false;
            string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataRoot));
            string? top = Path.GetPathRoot(full);
            if (string.IsNullOrEmpty(top) || string.Equals(Path.TrimEndingDirectorySeparator(top), full, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrWhiteSpace(userProfile))
            {
                string profile = Path.TrimEndingDirectorySeparator(Path.GetFullPath(userProfile));
                if (string.Equals(profile, full, StringComparison.OrdinalIgnoreCase)) return false;
                if (profile.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (NotSupportedException) { return false; }
        catch (PathTooLongException) { return false; }
    }

    public static UninstallResult Run(string dataRoot)
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!IsSafeRoot(dataRoot, profile))
            return new UninstallResult(0, false, false, "unsafe data root");

        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataRoot));
        if (!Directory.Exists(root))
            return new UninstallResult(0, false, false, null);
        if (IsReparse(root))
            return new UninstallResult(0, false, false, "data root is a reparse point");

        int deleted = 0;
        try
        {
            foreach (string path in SafeEnumerateFiles(root))
            {
                string name = Path.GetFileName(path);
                if (IsOwnedName(name) && TryDeleteFile(path)) deleted++;
            }

            string logs = Path.Combine(root, LogsFolder);
            if (Directory.Exists(logs)) deleted += CleanLogs(logs);

            bool skinsKept = false;
            string skins = Path.Combine(root, SkinsFolder);
            if (Directory.Exists(skins))
            {
                if (IsReparse(skins)) skinsKept = true;
                else if (IsEmptyDir(skins)) { if (!TryDeleteDir(skins)) skinsKept = true; }
                else skinsKept = true;
            }

            bool rootRemoved = false;
            if (IsEmptyDir(root)) rootRemoved = TryDeleteDir(root);
            return new UninstallResult(deleted, skinsKept, rootRemoved, null);
        }
        catch (IOException) { return new UninstallResult(deleted, false, false, null); }
        catch (UnauthorizedAccessException) { return new UninstallResult(deleted, false, false, null); }
    }

    private static bool IsOwnedName(string name)
    {
        foreach (string n in ExactNames)
            if (string.Equals(name, n, StringComparison.OrdinalIgnoreCase)) return true;
        return name.EndsWith(".bad", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
    }

    private static int CleanLogs(string logs)
    {
        int deleted = 0;
        if (IsReparse(logs))
        {
            // Unlink the junction/symlink itself, never its target.
            try { Directory.Delete(logs, false); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return 0;
        }
        foreach (string f in SafeEnumerateFiles(logs))
            if (TryDeleteFile(f)) deleted++;
        try
        {
            foreach (string d in Directory.EnumerateDirectories(logs))
                if (IsReparse(d) || IsEmptyDir(d)) TryDeleteDir(d);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        if (IsEmptyDir(logs)) TryDeleteDir(logs);
        return deleted;
    }

    private static IEnumerable<string> SafeEnumerateFiles(string dir)
    {
        try { return Directory.GetFiles(dir); }
        catch (IOException) { return Array.Empty<string>(); }
        catch (UnauthorizedAccessException) { return Array.Empty<string>(); }
    }

    private static bool IsReparse(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool IsEmptyDir(string dir)
    {
        try { return !Directory.EnumerateFileSystemEntries(dir).Any(); }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool TryDeleteFile(string path)
    {
        try { File.Delete(path); return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static bool TryDeleteDir(string path)
    {
        try { Directory.Delete(path, false); return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}

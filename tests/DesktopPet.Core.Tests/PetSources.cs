namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 11 D-21: the union of the controller source files (src/DesktopPet.App/PetController*.cs and PetInstance*.cs).
/// Source-scan guards read this instead of PetController.cs alone, so code may move between those files without
/// breaking a guard or hiding a token. PetController.cs comes first, the others follow in ordinal name order.
/// </summary>
internal static class PetSources
{
    public static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    public static bool IsControllerFile(string fileName) =>
        fileName.EndsWith(".cs", StringComparison.Ordinal)
        && (fileName.StartsWith("PetController", StringComparison.Ordinal)
            || fileName.StartsWith("PetInstance", StringComparison.Ordinal));

    /// <summary>Full paths of the union files, PetController.cs first, the rest in ordinal name order.</summary>
    public static IReadOnlyList<string> Files() => Files(Path.Combine(FindRepoRoot(), "src", "DesktopPet.App"));

    public static IReadOnlyList<string> Files(string appDir) =>
        Directory.EnumerateFiles(appDir, "*.cs", SearchOption.TopDirectoryOnly)
            .Where(f => IsControllerFile(Path.GetFileName(f)))
            .OrderBy(f => Path.GetFileName(f) == "PetController.cs" ? 0 : 1)
            .ThenBy(f => Path.GetFileName(f), StringComparer.Ordinal)
            .ToList();

    public static string Controller() => Controller(Path.Combine(FindRepoRoot(), "src", "DesktopPet.App"));

    public static string Controller(string appDir) => string.Concat(Files(appDir).Select(File.ReadAllText));

    public static string[] ControllerLines() => ControllerLines(Path.Combine(FindRepoRoot(), "src", "DesktopPet.App"));

    public static string[] ControllerLines(string appDir) => Files(appDir).SelectMany(File.ReadAllLines).ToArray();

    /// <summary>File name of the first union file containing the token, or null.</summary>
    public static string? FileHolding(string token) => FileHolding(Path.Combine(FindRepoRoot(), "src", "DesktopPet.App"), token);

    public static string? FileHolding(string appDir, string token) =>
        Files(appDir).Where(f => File.ReadAllText(f).Contains(token, StringComparison.Ordinal))
            .Select(f => Path.GetFileName(f)).FirstOrDefault();
}

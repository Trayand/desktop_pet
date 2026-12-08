using System.Runtime.CompilerServices;

namespace DesktopPet.Tests;

// DEF-3: AppPaths.DataRoot is resolved once from DESKTOPPET_DATA_DIR on first touch, so the redirect has to
// happen before any test code runs. Unset (or equal to the real %APPDATA%\DesktopPet) -> a unique temp dir.
internal static class TestEnvironment
{
    /// <summary>DESKTOPPET_DATA_DIR as it was before the initializer ran (null if unset).</summary>
    internal static string? OriginalDataDir { get; private set; }

    [ModuleInitializer]
    internal static void Init()
    {
        const string name = "DESKTOPPET_DATA_DIR";
        var real = Normalize(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopPet"));
        var current = Environment.GetEnvironmentVariable(name);
        OriginalDataDir = current;
        if (!string.IsNullOrWhiteSpace(current) && !string.Equals(Normalize(current), real, StringComparison.OrdinalIgnoreCase))
            return; // explicitly set to a non-real path: leave it alone

        var dir = Path.Combine(Path.GetTempPath(), "DesktopPetTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        Environment.SetEnvironmentVariable(name, dir);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DESKTOPPET_TEST_KEEP"))) return;
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        };
    }

    private static string Normalize(string path) => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}

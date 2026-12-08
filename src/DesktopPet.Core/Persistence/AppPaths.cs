namespace DesktopPet.Core.Persistence;

public static class AppPaths
{
    public const string DataDirEnvVar = "DESKTOPPET_DATA_DIR";

    // Roaming AppData, deliberately NOT %LOCALAPPDATA%\DesktopPet which is the Velopack install root.
    // DESKTOPPET_DATA_DIR overrides the root so tests and dev scripts never touch the owner's real data.
    public static string DataRoot { get; } = Resolve(Environment.GetEnvironmentVariable(DataDirEnvVar));

    public static string Resolve(string? overrideDir) =>
        !string.IsNullOrWhiteSpace(overrideDir)
            ? overrideDir
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopPet");
}

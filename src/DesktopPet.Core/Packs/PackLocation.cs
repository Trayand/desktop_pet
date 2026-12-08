namespace DesktopPet.Core.Packs;

public static class PackLocation
{
    public const string EnvVar = "DESKTOPPET_PACK_DIR";

    // Blank override = built-in pack folder. The override is a dev/test feature; the folder still goes through validation.
    public static string Resolve(string? overrideDir, string builtinDir) =>
        !string.IsNullOrWhiteSpace(overrideDir) ? overrideDir : builtinDir;

    public static string Current(string builtinDir) =>
        Resolve(Environment.GetEnvironmentVariable(EnvVar), builtinDir);
}

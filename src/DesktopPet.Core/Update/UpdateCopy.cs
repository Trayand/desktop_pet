namespace DesktopPet.Core.Update;

/// <summary>Locked user-facing update strings (D-04). No URLs, paths or user names.</summary>
public static class UpdateCopy
{
    public const string AutoCheckLabel = "Check for updates automatically";
    public const string CheckNowLabel = "Check now";
    public const string OpenLogsLabel = "Open logs folder";

    public static string StatusLine(UpdateStatus status, string? stagedVersion, string currentVersion) => status switch
    {
        UpdateStatus.NotConfigured => "Updates are not configured in this build",
        UpdateStatus.Off => "Automatic updates are off",
        UpdateStatus.Checking => "Checking for updates...",
        UpdateStatus.UpToDate => "You are up to date",
        UpdateStatus.Downloading => "Downloading an update...",
        UpdateStatus.Staged => $"Version {stagedVersion} is ready and installs when you quit",
        UpdateStatus.CheckFailedOffline => "Last check failed (offline)",
        UpdateStatus.VerificationFailed => $"Update failed verification; still on v{currentVersion}",
        UpdateStatus.Disabled => "Updates work in the installed version",
        _ => "Waiting to check for updates",
    };
}

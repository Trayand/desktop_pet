using DesktopPet.Core.Logging;
using DesktopPet.Core.Settings;
using Microsoft.Win32;

namespace DesktopPet.Platform.Windows;

/// <summary>Reads the Task Manager StartupApproved flag (A9: community-reported layout, odd first byte = disabled).</summary>
public static class StartupApproved
{
    public static bool IsDisabled(byte[]? data) => data is { Length: > 0 } && (data[0] & 1) == 1;
}

/// <summary>
/// HKCU Run value adapter for start-with-Windows (D-16). HKCU only; the value name is always
/// AutostartCommand.RunValueName; key paths are constructor arguments so tests never touch the real Run key.
/// </summary>
public sealed class RunKeyAutostart
{
    public const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string DefaultApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const int MaxCommandLength = 1024;

    private readonly string _runKeyPath;
    private readonly string _approvedKeyPath;

    public RunKeyAutostart(string runKeyPath, string approvedKeyPath)
    {
        if (string.IsNullOrWhiteSpace(runKeyPath)) throw new ArgumentException("Empty key path.", nameof(runKeyPath));
        if (string.IsNullOrWhiteSpace(approvedKeyPath)) throw new ArgumentException("Empty key path.", nameof(approvedKeyPath));
        _runKeyPath = runKeyPath;
        _approvedKeyPath = approvedKeyPath;
    }

    public static RunKeyAutostart ForCurrentUser() => ResolveForCurrentUser(
#if DEBUG
        Environment.GetEnvironmentVariable("DESKTOPPET_RUN_KEY_OVERRIDE")
#else
        null
#endif
    );

    /// <summary>Test seam: the override is honoured only in DEBUG builds and only under Software\DesktopPet.</summary>
    internal static RunKeyAutostart ResolveForCurrentUser(string? debugOverride)
    {
#if DEBUG
        if (!string.IsNullOrEmpty(debugOverride)
            && debugOverride.StartsWith(@"Software\DesktopPet", StringComparison.OrdinalIgnoreCase)
            && !debugOverride.Contains(".."))
            return new RunKeyAutostart(debugOverride, debugOverride + @"\Approved");
#endif
        return new RunKeyAutostart(DefaultRunKeyPath, DefaultApprovedKeyPath);
    }

    internal string RunKeyPath => _runKeyPath;

    public bool IsPresent() => ReadValue() is not null;

    public string? ReadValue()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: false);
        return key?.GetValue(AutostartCommand.RunValueName) as string;
    }

    public void Set(string command)
    {
        if (string.IsNullOrEmpty(command)) throw new ArgumentException("Command is empty.", nameof(command));
        if (command.Length > MaxCommandLength) throw new ArgumentException("Command too long.", nameof(command));
        foreach (char c in command)
            if (char.IsControl(c)) throw new ArgumentException("Command contains a control character.", nameof(command));
        using var key = Registry.CurrentUser.CreateSubKey(_runKeyPath, writable: true);
        key.SetValue(AutostartCommand.RunValueName, command, RegistryValueKind.String);
        LocalLog.Default.Write("INFO", "autostart on");
    }

    public void Remove()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_runKeyPath, writable: true);
        if (key is null) return;
        key.DeleteValue(AutostartCommand.RunValueName, throwOnMissingValue: false);
        LocalLog.Default.Write("INFO", "autostart off");
    }

    /// <summary>Deletes only the StartupApproved value for DesktopPet (D-15). Never throws on a missing key or value.</summary>
    public void RemoveApprovedEntry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_approvedKeyPath, writable: true);
        if (key is null) return;
        key.DeleteValue(AutostartCommand.RunValueName, throwOnMissingValue: false);
        LocalLog.Default.Write("INFO", "autostart approved entry removed");
    }

    public bool IsDisabledInTaskManager()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_approvedKeyPath, writable: false);
        return StartupApproved.IsDisabled(key?.GetValue(AutostartCommand.RunValueName) as byte[]);
    }
}

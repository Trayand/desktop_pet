using DesktopPet.Core.Shell;

namespace DesktopPet.Platform.Windows.Shell;

/// <summary>
/// Inert shell: reads report NotReady, writes are Refused, no COM object or thread is ever created.
/// Selected by DESKTOPPET_SHELL=none. That seam exists only so scripted smokes never touch the real desktop;
/// unset (or any other value) is the shipping behaviour: the real read-only shell.
/// </summary>
public sealed class NullDesktopShell : IDesktopShellReader, IDesktopIconWriter
{
    public ShellReadResult ReadSnapshot() => new(ShellFailure.NotReady, null);
    public ShellPositionResult ReadPosition(string nameHash) => new(ShellFailure.NotReady, null);
    public void Invalidate() { }
    public ShellWriteResult MoveIcon(string nameHash, int x, int y, MovePurpose purpose) => new(ShellFailure.Refused, null);
}

/// <summary>Chooses the shell once at startup. The environment read is injected so tests need no process-wide state.</summary>
public static class DesktopShellFactory
{
    public const string EnvName = "DESKTOPPET_SHELL";

    public static IDesktopShellReader Create(Func<string?>? envReader = null)
    {
        var value = (envReader ?? (() => Environment.GetEnvironmentVariable(EnvName)))();
        return string.Equals(value?.Trim(), "none", StringComparison.OrdinalIgnoreCase)
            ? new NullDesktopShell()
            : new DesktopShell();
    }

    /// <summary>Same instance for the two known shells; anything else gets an inert writer.</summary>
    public static IDesktopIconWriter WriterOf(IDesktopShellReader reader) => reader switch
    {
        DesktopShell s => s,
        NullDesktopShell n => n,
        _ => new NullDesktopShell(),
    };
}

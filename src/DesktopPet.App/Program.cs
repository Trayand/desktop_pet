using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Persistence;
using Velopack;

namespace DesktopPet.App;

internal static class Program
{
    // Held in a static for the whole process lifetime (SHELL-05).
    private static Mutex? s_single;

    [STAThread]
    public static int Main(string[] args)
    {
        // DEF-1: log-only hooks, registered before anything else runs. They fire on arbitrary threads and must never
        // touch the UI-thread-only failure budget. AppDomain: process is terminating (cannot be cancelled).
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LocalLog.Default.Write("FATAL", $"AppDomain unhandled exception (terminating={e.IsTerminating})", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LocalLog.Default.Write("ERROR", "Unobserved task exception", e.Exception);
            e.SetObserved();
        };

        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ =>
            {
                // D-15: synchronous, no UI, no network. The single INFO line goes first because the data
                // cleanup removes the logs folder and a later write would recreate it.
                LocalLog.Default.Write("INFO", "Uninstall hook: cleanup start");
                try { DesktopPet.Platform.Windows.RunKeyAutostart.ForCurrentUser().Remove(); }
                catch (Exception ex) { LocalLog.Default.Write("ERROR", "Uninstall autostart cleanup failed", ex); }
                try { DesktopPet.Platform.Windows.RunKeyAutostart.ForCurrentUser().RemoveApprovedEntry(); }
                catch (Exception ex) { LocalLog.Default.Write("ERROR", "Uninstall approved-entry cleanup failed", ex); }
                try { UninstallCleanup.Run(AppPaths.DataRoot); }
                catch { /* cannot be logged: a write would recreate the logs folder */ }
            })
            .Run();

        s_single = new Mutex(initiallyOwned: true, name: @"Local\DesktopPet-6f1c2e0a", out var createdNew);
        if (!createdNew) return 0; // second launch: silent exit in Phase 1

        var exitCode = -1;
        try
        {
            LocalLog.Default.Write("INFO", $"Start pid={Environment.ProcessId} version={GetVersion()} os={Environment.OSVersion.Version}");
            exitCode = BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
            return exitCode;
        }
        finally
        {
            LocalLog.Default.Write("INFO", $"Exit code={exitCode}");
            s_single.ReleaseMutex();
        }
    }

    internal static string GetVersion()
    {
        var v = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
        var plus = v.IndexOf('+');
        return plus >= 0 ? v[..plus] : v; // strip the source-revision suffix
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}

using System.Diagnostics;
using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows;
using DesktopPet.Platform.Windows.Shell;

namespace IconSpike;

/// <summary>
/// D-16 Windows 11 spike entry and READ-ONLY steps S0-S4. This file only ever holds the shell as an
/// IDesktopShellReader, so the compiler prevents any write call here. Write-capable steps live in Steps.cs
/// behind SpikeWriteGuard. Output: console plus %LOCALAPPDATA%\DesktopPetSpike\spike-STAMP.txt.
/// Privacy (D-17): only item indices and 8-character hash prefixes are printed, never names or paths.
/// The pipeline never runs this tool; a human does, later, on a throwaway account.
/// </summary>
internal static class Program
{
    private static StreamWriter? s_file;

    internal static void Say(string line)
    {
        Console.WriteLine(line);
        s_file?.WriteLine(line);
        s_file?.Flush();
    }

    internal static string Short(string hash) => hash.Length >= 8 ? hash[..8] : hash;

    internal static string SpikeRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopPetSpike");

    private static int Main(string[] args)
    {
        var step = "S0";
        var crash = false;
        long hwnd = 0;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--step" when i + 1 < args.Length: step = args[++i].ToUpperInvariant(); break;
                case "--read": step = "S0"; break;
                case "--crash": crash = true; break;
                case "--hwnd" when i + 1 < args.Length: long.TryParse(args[++i], out hwnd); break;
            }
        }

        Directory.CreateDirectory(SpikeRoot);
        s_file = new StreamWriter(Path.Combine(SpikeRoot, $"spike-{DateTime.Now:yyyyMMdd-HHmmss}.txt"));
        try
        {
            Say($"IconSpike step {step}. Nothing here is a verification until a human reads the result.");
            switch (step)
            {
                case "S0": RunS0(); break;
                case "S1": RunS1(); break;
                case "S2": RunS2(); break;
                case "S3": RunS3(); break;
                case "S4": RunS4(); break;
                case "NOTES": Steps.Notes(Say); break;
                case "W1" or "W2" or "W4" or "W5" or "C1" or "C2" or "T10":
                    return Steps.RunWriteStep(step, crash, hwnd, Say, Short);
                default:
                    Say($"Unknown step '{step}'. Use S0..S4, W1, W2, W4, W5, C1, C2, T10 or NOTES.");
                    return 2;
            }
            return 0;
        }
        finally
        {
            s_file?.Dispose();
        }
    }

    private static string FailureText(ShellFailure f) => f.ToString();

    private static void RunS0()
    {
        using var shell = new DesktopShell();
        IDesktopShellReader reader = shell;
        var r = reader.ReadSnapshot();
        if (!r.Ok || r.Snapshot is null)
        {
            Say($"S0 FAIL: snapshot unavailable, failure kind {FailureText(r.Failure)}. Nothing was verified.");
            return;
        }

        var s = r.Snapshot;
        Say($"S0 INFO: items={s.Icons.Count} autoArrange={s.AutoArrange} snapToGrid={(s.SnapToGrid?.ToString() ?? "unreadable")} iconsHidden={s.IconsHidden}");
        Say($"S0 INFO: spacing=({s.SpacingX},{s.SpacingY}) defaultSpacing=({s.DefaultSpacingX},{s.DefaultSpacingY}) iconSize={s.IconSizePx}");
        var show = Math.Min(20, s.Icons.Count);
        for (var i = 0; i < show; i++)
        {
            var ic = s.Icons[i];
            Say($"S0 ICON #{i} hash={Short(ic.NameHash)} x={ic.X} y={ic.Y} fs={ic.IsFileSystem}");
        }

        var monitors = MonitorProvider.GetMonitors();
        foreach (var m in monitors)
            Say($"S0 MONITOR #{m.Index} bounds=({m.Bounds.Left},{m.Bounds.Top},{m.Bounds.Right},{m.Bounds.Bottom}) dpi={m.Dpi} primary={m.IsPrimary}");

        var neg = s.Icons.Any(i => i.X < 0 || i.Y < 0);
        var beyond = monitors.Count > 0 && s.Icons.Any(i => i.X > monitors.Max(m => m.Bounds.Right) || i.Y > monitors.Max(m => m.Bounds.Bottom));
        Say($"S0 INFO (for the human to judge): negativePositions={neg} beyondVirtualScreen={beyond}. " +
            "H1 = positions are virtual-screen pixels, H2 = positions relative to the desktop work area, H3 = positions in another unit. " +
            "Compare the listed positions with where the icons really are, then decide which hypothesis holds.");
    }

    private static void RunS1()
    {
        using var shell = new DesktopShell();
        IDesktopShellReader reader = shell;
        var first = reader.ReadSnapshot();
        if (!first.Ok || first.Snapshot is null || first.Snapshot.Icons.Count == 0)
        {
            Say($"S1 FAIL: snapshot unavailable or empty, failure kind {FailureText(first.Failure)}.");
            return;
        }

        var hash = first.Snapshot.Icons[0].NameHash;
        var times = new List<double>();
        var failures = 0;
        for (var i = 0; i < 100; i++)
        {
            var sw = Stopwatch.StartNew();
            var p = reader.ReadPosition(hash);
            sw.Stop();
            if (!p.Ok) failures++;
            times.Add(sw.Elapsed.TotalMilliseconds);
        }

        times.Sort();
        var p95 = times[(int)Math.Ceiling(times.Count * 0.95) - 1];
        var total = Stopwatch.StartNew();
        var snap = reader.ReadSnapshot();
        total.Stop();
        Say($"S1 INFO: ReadPosition p95={p95:F2} ms (budget 10 ms), failures={failures}/100");
        Say($"S1 INFO: ReadSnapshot total={total.Elapsed.TotalMilliseconds:F2} ms (budget 20 ms), ok={snap.Ok}");
        Say(p95 <= 10 && failures == 0 ? "S1 PASS: ReadPosition within budget." : "S1 FAIL: ReadPosition over budget or failing.");
        Say(total.Elapsed.TotalMilliseconds <= 20 && snap.Ok ? "S1 PASS: ReadSnapshot within budget." : "S1 FAIL: ReadSnapshot over budget or failing.");
    }

    private static void RunS2()
    {
        using var shell = new DesktopShell();
        IDesktopShellReader reader = shell;

        void Report(string label)
        {
            reader.Invalidate();
            var r = reader.ReadSnapshot();
            var hidden = DesktopIconsHidden.Read();
            Say($"S2 {label}: DesktopIconsHidden.Read={(hidden?.ToString() ?? "unreadable")} snapshotFailure={FailureText(r.Failure)} snapshotHidden={(r.Snapshot?.IconsHidden.ToString() ?? "n/a")}");
        }

        Report("before");
        Console.WriteLine("Right-click the desktop, View, turn OFF 'Show desktop icons', then press Enter.");
        Console.ReadLine();
        Report("icons off");
        Console.WriteLine("Turn 'Show desktop icons' back ON, then press Enter.");
        Console.ReadLine();
        Report("icons on again");
        Say("S2 INFO: PASS needs: Hidden reads true when off and false when on; the snapshot reports a clean failure kind (not a crash) while hidden.");
    }

    private static void RunS3()
    {
        Say("S3: run only in the test account. For 60 s the failure kind is printed every 500 ms.");
        Say("S3: during this time restart Explorer once (Task Manager, Windows Explorer, Restart) and watch the kind change and recover.");
        using var shell = new DesktopShell();
        IDesktopShellReader reader = shell;
        var start = DateTime.UtcNow;
        string? last = null;
        while ((DateTime.UtcNow - start).TotalSeconds < 60)
        {
            var r = reader.ReadSnapshot();
            var k = FailureText(r.Failure);
            Say($"S3 t={(DateTime.UtcNow - start).TotalSeconds:F1}s kind={k}");
            if (last is not null && last != k) reader.Invalidate();
            last = k;
            Thread.Sleep(500);
        }

        Say("S3 INFO: PASS if the kind left None while Explorer restarted and returned to None without restarting this tool.");
    }

    private static void RunS4()
    {
        using var shell = new DesktopShell();
        IDesktopShellReader reader = shell;

        void Report(string label)
        {
            var r = reader.ReadSnapshot();
            if (!r.Ok || r.Snapshot is null) { Say($"S4 {label}: snapshot unavailable, kind {FailureText(r.Failure)}"); return; }
            Say($"S4 {label}: SnapToGrid={(r.Snapshot.SnapToGrid?.ToString() ?? "unreadable")} LooksAlignedToGrid={ShellPreconditions.LooksAlignedToGrid(r.Snapshot)}");
        }

        Report("before");
        Console.WriteLine("Right-click the desktop, View, toggle 'Align icons to grid', then press Enter.");
        Console.ReadLine();
        reader.Invalidate();
        Report("after toggle");
        Say("S4 INFO: PASS needs SnapToGrid to flip with the toggle, or LooksAlignedToGrid to catch it. If SnapToGrid never changes it is not reliable (the app already fails closed).");
    }
}

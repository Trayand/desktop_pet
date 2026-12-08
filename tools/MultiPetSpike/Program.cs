using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;

namespace MultiPetSpike;

/// <summary>
/// D-27 throwaway spike: N PetWindow instances driven by ONE LoopHost. Resting-idle wake model taken from
/// LoopWakeBudgetTests / RestingWakeScenario: idle clip frame period 0.4 s, revalidate pass every 5 s,
/// one minimum deadline over all pets. Usage: MultiPetSpike N seconds. Prints counts and numbers only.
/// Uses no data folder. Needs SPIKE_MULTIPET (set by scripts/spike-multi-pets.ps1) for the wake counter.
/// </summary>
internal static class Program
{
    private const double FramePeriod = RestingFramePeriod;
    private const double RestingFramePeriod = 0.4, RevalidatePeriod = 5.0;

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg { public nint Hwnd; public uint Message; public nint WParam; public nint LParam; public uint Time; public int X, Y; }

    [DllImport("user32.dll")] private static extern bool PeekMessageW(out Msg m, nint h, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Msg m);
    [DllImport("user32.dll")] private static extern nint DispatchMessageW(ref Msg m);
    [DllImport("user32.dll")] private static extern uint MsgWaitForMultipleObjects(uint n, nint[] handles, bool all, uint ms, uint mask);

    private static FrameBuffer Frame(byte shade)
    {
        const int size = 64;
        var f = new FrameBuffer { Width = size, Height = size, Bgra = new byte[size * size * 4], OpaqueBounds = new PxRect(0, 0, size, size) };
        for (var i = 0; i < f.Bgra.Length; i += 4)
        {
            f.Bgra[i] = shade; f.Bgra[i + 1] = shade; f.Bgra[i + 2] = 200; f.Bgra[i + 3] = 255;
        }
        return f;
    }

    private static int Main(string[] args)
    {
        var n = args.Length > 0 && int.TryParse(args[0], out var a) ? Math.Clamp(a, 1, PetLimitsCeiling) : 1;
        var seconds = args.Length > 1 && int.TryParse(args[1], out var s) ? Math.Max(5, s) : 60;

        var windows = new PetWindow[n];
        var frames = new[] { Frame(40), Frame(120) };
        var phase = new int[n];
        var nextFrame = new double[n];
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < n; i++)
        {
            windows[i] = PetWindow.Create();
            windows[i].Present(frames[0], new PxPoint(100 + i * 90, 100));
            nextFrame[i] = clock.Elapsed.TotalSeconds + FramePeriod * (1 + i / (double)n);
        }
        var nextReval = clock.Elapsed.TotalSeconds + RevalidatePeriod;

        var posted = new ConcurrentQueue<Action>();
        var signal = new AutoResetEvent(false);
        LoopHost? loop = null;
        long presents = 0, lastFires = 0, lastPresents = 0;
        double lastReport = 0;

        void Tick()
        {
            var now = clock.Elapsed.TotalSeconds;
            for (var i = 0; i < n; i++)
            {
                if (now < nextFrame[i]) continue;
                phase[i] ^= 1;
                windows[i].Present(frames[phase[i]], new PxPoint(100 + i * 90, 100)); // frame change only
                presents++;
                nextFrame[i] += FramePeriod;
                if (nextFrame[i] <= now) nextFrame[i] = now + FramePeriod;
            }
            if (now >= nextReval) nextReval = now + RevalidatePeriod;
            if (now - lastReport >= 1.0)
            {
                var fires = TimerFiresValue();
                Console.WriteLine($"t={now:F0} TimerFires/s={fires - lastFires} presents/s={presents - lastPresents}");
                lastFires = fires; lastPresents = presents; lastReport = now;
            }
            // ONE minimum deadline over all pets plus the revalidate pass.
            var min = nextReval;
            for (var i = 0; i < n; i++) min = Math.Min(min, nextFrame[i]);
            loop!.Schedule(TimeSpan.FromSeconds(Math.Max(0.001, min - clock.Elapsed.TotalSeconds)));
        }

        loop = new LoopHost(Tick, act => { posted.Enqueue(act); signal.Set(); });
        loop.Schedule(TimeSpan.FromMilliseconds(50));

        var handle = signal.SafeWaitHandle.DangerousGetHandle();
        var end = Stopwatch.StartNew();
        while (end.Elapsed.TotalSeconds < seconds)
        {
            MsgWaitForMultipleObjects(1, [handle], false, 500, 0x4FF);
            while (PeekMessageW(out var m, 0, 0, 0, 1)) { TranslateMessage(ref m); DispatchMessageW(ref m); }
            while (posted.TryDequeue(out var act)) act();
        }

        var priv = Process.GetCurrentProcess().PrivateMemorySize64;
        Console.WriteLine($"PrivateBytesPerPet={priv / n}");
        loop.Dispose();
        foreach (var w in windows) w.Dispose();
        return 0;
    }

    private const int PetLimitsCeiling = DesktopPet.Core.Persistence.PetLimits.HardCeiling;

    private static long TimerFiresValue()
    {
#if SPIKE_MULTIPET
        return LoopHost.TimerFires;
#else
        return -1;
#endif
    }
}

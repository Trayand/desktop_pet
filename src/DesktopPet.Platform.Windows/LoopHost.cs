using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// OVL-05 loop: one background thread sleeps in WaitForMultipleObjects (INFINITE) on a high-resolution
/// waitable timer, a wake event and a stop event. Nothing scheduled means zero wakeups.
/// The thread never touches the HWND: when the timer fires it posts the tick to the UI thread.
/// No timeBeginPeriod, no polling, no per-tick allocations (the tick delegate is reused).
/// </summary>
public sealed unsafe class LoopHost : IDisposable
{
    private const long NoRequest = long.MinValue;
    private const long CancelRequest = -1;

    private readonly Action _tick;
    private readonly Thread _thread;
    private readonly HANDLE _timer;
    private readonly AutoResetEvent _wake = new(false);
    private readonly ManualResetEvent _stop = new(false);
    private long _request = NoRequest; // 100-ns ticks until due (>= 0), CancelRequest, or NoRequest
    private bool _disposed;

#if SPIKE_MULTIPET
    /// <summary>D-27 spike only: timer fires seen by the loop thread. Not compiled without the symbol.</summary>
    public static long TimerFires;
#endif

    /// <param name="onTick">Runs on the UI thread.</param>
    /// <param name="post">Marshals an action to the UI thread (Dispatcher.UIThread.Post).</param>
    public LoopHost(Action onTick, Action<Action> post)
    {
        _timer = PInvoke.CreateWaitableTimerEx(null, (PCWSTR)null,
            PInvoke.CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, (uint)SYNCHRONIZATION_ACCESS_RIGHTS.TIMER_ALL_ACCESS);
        if (_timer.IsNull) throw new InvalidOperationException("CreateWaitableTimerEx failed: " + System.Runtime.InteropServices.Marshal.GetLastWin32Error());

        _tick = onTick;
        // Captured once; the thread reuses it for every timer fire.
        var posted = () => post(_tick);
        _thread = new Thread(() => Run(posted)) { IsBackground = true, Name = "DesktopPet.Loop" };
        _thread.Start();
    }

    /// <summary>Requests one tick after <paramref name="wait"/>; null cancels the timer so the thread sleeps forever.</summary>
    public void Schedule(TimeSpan? wait)
    {
        if (_disposed) return;
        // Minimum 1 ms so a "due now" tick still goes through the timer instead of spinning.
        var ticks = wait is { } w ? Math.Max(w.Ticks, TimeSpan.TicksPerMillisecond) : CancelRequest;
        Volatile.Write(ref _request, ticks);
        _wake.Set();
    }

    /// <summary>Requests an immediate tick.</summary>
    public void Wake() => Schedule(TimeSpan.Zero);

    private void Run(Action posted)
    {
        var handles = stackalloc HANDLE[3];
        handles[0] = _timer;
        handles[1] = new HANDLE(_wake.SafeWaitHandle.DangerousGetHandle());
        handles[2] = new HANDLE(_stop.SafeWaitHandle.DangerousGetHandle());

        while (true)
        {
            var r = (uint)PInvoke.WaitForMultipleObjects(3, handles, false, PInvoke.INFINITE);
            switch (r)
            {
                case 0: // timer fired (one-shot)
#if SPIKE_MULTIPET
                    Interlocked.Increment(ref TimerFires);
#endif
                    posted();
                    break;
                case 1: // schedule changed
                    var req = Interlocked.Exchange(ref _request, NoRequest);
                    if (req == CancelRequest)
                    {
                        PInvoke.CancelWaitableTimer(_timer);
                    }
                    else if (req != NoRequest)
                    {
                        long due = -req; // negative = relative, in 100-ns units
                        if (!PInvoke.SetWaitableTimerEx(_timer, &due, 0, null, null, null, 0))
                        {
                            // TODO(DIST-04): route to local log; stderr is discarded in WinExe
                            Console.Error.WriteLine("SetWaitableTimerEx failed: " + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                        }
                    }
                    break;
                default: // stop (2) or failure
                    if (r != 2)
                    {
                        // WAIT_FAILED or WAIT_ABANDONED_*: the loop thread ends and the pet freezes. Make that visible.
                        // TODO(DIST-04): route to local log; stderr is discarded in WinExe
                        Console.Error.WriteLine("LoopHost wait failed: result=0x" + r.ToString("X") +
                            " lastError=" + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                    }
                    return;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stop.Set();
        // Only release the handles once the thread has really exited. If Join times out the thread may still be
        // waiting on them, so closing would risk a use-after-free on a reused handle. The leak on a join timeout
        // is deliberate.
        if (_thread.Join(1000))
        {
            PInvoke.CloseHandle(_timer);
            _wake.Dispose();
            _stop.Dispose();
        }
    }
}

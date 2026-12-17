using DesktopPet.Core;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Single owner of emote state, the bubble rate limit, bubble windows and (Task 2) the quit prompt.
/// No timers: expiry is polled through <see cref="Tick"/>. UI thread only.
/// </summary>
public sealed class EffectsHost : IDisposable
{
    private readonly EmoteCompositor _compositor = new();
    private readonly BubbleLimiter _limiter = new();
    private EmoteState _emotes = new();
    private Emote _stateEmote = Emote.None;
    private Emote _lastVisible = Emote.None;
    private TimeSpan _lastNow;
    private int _emoteVersion;

    private BubbleWindow? _bubble;
    private bool _disposed;

    /// <summary>Bubble scale; the controller sets it when the pet scale changes.</summary>
    public double Scale { get; set; } = 1.0;

    public int EmoteVersion => _emoteVersion;

    public bool HasBubbleWindow => _bubble is not null;

    /// <summary>Returns the same instance when no emote is visible; composites are cached per (frame, emote).</summary>
    public FrameBuffer ApplyEmote(FrameBuffer petFrame, TimeSpan now)
    {
        Observe(now);
        return _compositor.Compose(petFrame, _emotes.Current(now));
    }

    public void ShowEmote(Emote emote, TimeSpan now, TimeSpan duration)
    {
        _emotes.Show(emote, now, duration);
        Observe(now);
    }

    public void SetStateEmote(Emote emote)
    {
        _stateEmote = emote;
        _emotes.SetState(emote);
        Observe(_lastNow);
    }

    // EmoteVersion changes only when the visible emote changes, so the Present dedupe stays correct (D-21).
    private void Observe(TimeSpan now)
    {
        _lastNow = now;
        var cur = _emotes.Current(now);
        if (cur != _lastVisible)
        {
            _lastVisible = cur;
            _emoteVersion++;
        }
    }

    // D-10, D-18: bubbles are always on (no setting); text comes only from BubbleKey; at most one routine per 20 s.
    public bool TryBubble(BubbleKey key, TimeSpan now, bool critical, bool blocked, PxRect petRect, PxRect workArea)
    {
        if (_disposed || _quit is not null) return false;
        if (!_limiter.TryShow(key, now, critical, blocked)) return false;
        CloseBubble(release: false);
        try
        {
            var frame = BubbleText.RenderText(key, Scale);
            var place = BubbleLayout.Place(petRect, workArea, frame.Width, frame.Height);
            var w = BubbleWindow.Create(false);
            _bubble = w;
            w.Present(frame, place.TopLeft);
            _bubbleFrame = frame;
            return true;
        }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Bubble show failed", ex);
            CloseBubble();
            return false;
        }
    }

    /// <summary>
    /// ADR 0010: shows the pet's name for the normal bubble time. A direct user action, so it replaces a routine
    /// bubble and ignores the routine limit; it never replaces the quit prompt. The name is not logged.
    /// </summary>
    public bool TryNameBubble(string name, TimeSpan now, PxRect petRect, PxRect workArea)
    {
        if (_disposed || _quit is not null) return false;
        _limiter.TryShow(BubbleKey.Hi, now, critical: true, blocked: false);
        CloseBubble(release: false);
        try
        {
            var frame = BubbleText.RenderName(name, Scale);
            var place = BubbleLayout.Place(petRect, workArea, frame.Width, frame.Height);
            var w = BubbleWindow.Create(false);
            _bubble = w;
            w.Present(frame, place.TopLeft);
            _bubbleFrame = frame;
            return true;
        }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Name bubble failed", ex);
            CloseBubble();
            return false;
        }
    }

    private FrameBuffer? _bubbleFrame;

    public void Reposition(PxRect petRect, PxRect workArea)
    {
        if (_quit is not null && _quitFrame is not null)
        {
            try { _quit.Present(_quitFrame, BubbleLayout.Place(petRect, workArea, _quitFrame.Width, _quitFrame.Height).TopLeft); }
            catch (Exception ex) { DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Quit reposition failed", ex); }
        }
        if (_bubble is null || _bubbleFrame is null) return;
        try
        {
            var place = BubbleLayout.Place(petRect, workArea, _bubbleFrame.Width, _bubbleFrame.Height);
            _bubble.Present(_bubbleFrame, place.TopLeft);
        }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Bubble reposition failed", ex);
            CloseBubble();
        }
    }

    /// <summary>D-14: no reply within this many seconds means Stay.</summary>
    public const int QuitTimeoutSeconds = 8;

    private BubbleWindow? _quit;
    private FrameBuffer? _quitFrame;
    private TimeSpan _quitUntil;
    private Action? _onBye, _onStay, _onAborted;

    public bool QuitPromptActive => _quit is not null;

    /// <summary>
    /// Shows the interactive Bye/Stay bubble (critical: bypasses the routine limit, replaces a routine bubble).
    /// Returns false when one is already open. A HideAll while open fires <paramref name="onAborted"/> once so the
    /// caller can fall back to a dialog (I9); Dispose never fires it.
    /// </summary>
    public bool ShowQuitPrompt(TimeSpan now, PxRect petRect, PxRect workArea, Action onBye, Action onStay, Action? onAborted = null)
    {
        if (_disposed || _quit is not null) return false;
        BubbleWindow? w = null;
        try
        {
            CloseBubble(release: false);
            _limiter.TryShow(BubbleKey.Bye, now, critical: true, blocked: false);
            var (frame, regions) = BubbleText.RenderQuit(Scale);
            var place = BubbleLayout.Place(petRect, workArea, frame.Width, frame.Height);
            w = BubbleWindow.Create(true);
            w.SetRegions(regions);
            w.Chosen += OnChosen;
            _quit = w;
            _quitFrame = frame;
            _onBye = onBye;
            _onStay = onStay;
            _onAborted = onAborted;
            _quitUntil = now + TimeSpan.FromSeconds(QuitTimeoutSeconds);
            w.Present(frame, place.TopLeft);
            return true;
        }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Quit prompt show failed", ex);
            ClearQuit();
            if (w is not null && !ReferenceEquals(w, _quit)) SafeDispose(w);
            return false;
        }
    }

    // Test seam: same handler the BubbleWindow Chosen event uses.
    internal void SimulateChoice(QuitChoice c) => OnChosen(c);

    private void OnChosen(QuitChoice c)
    {
        if (c == QuitChoice.None || _quit is null) return;
        Resolve(c == QuitChoice.Bye);
    }

    // Exactly one of onBye/onStay fires: the window and callbacks are cleared before invoking (T-05-38, T-05-39).
    private void Resolve(bool bye)
    {
        var cb = bye ? _onBye : _onStay;
        ClearQuit();
        try { cb?.Invoke(); }
        catch (Exception ex) { DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Quit callback failed", ex); }
    }

    private void ClearQuit()
    {
        var w = _quit;
        _quit = null;
        _quitFrame = null;
        _onBye = _onStay = _onAborted = null;
        if (w is not null) SafeDispose(w);
    }

    private static void SafeDispose(BubbleWindow w)
    {
        try { w.Dispose(); }
        catch (Exception ex) { DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Bubble dispose failed", ex); }
    }

    public void Tick(TimeSpan now)
    {
        Observe(now);
        if (_bubble is not null && _limiter.Active(now) is null) CloseBubble();
        if (_quit is not null && now >= _quitUntil) Resolve(bye: false);
    }

    public TimeSpan? UntilNextExpiry(TimeSpan now)
    {
        TimeSpan? best = _emotes.UntilExpiry(now);
        if (_quit is not null)
        {
            var q = _quitUntil > now ? _quitUntil - now : TimeSpan.Zero;
            if (best is null || q < best) best = q;
        }
        if (_bubble is not null)
        {
            var b = _limiter.UntilExpiry(now);
            if (b is not null && (best is null || b < best)) best = b;
        }
        return best;
    }

    public void HideAll() => HideAll(false);

    /// <summary>D-20: with <paramref name="silentQuitAbort"/> an open quit bubble closes without any callback.</summary>
    public void HideAll(bool silentQuitAbort)
    {
        CloseBubble();
        if (_quit is not null)
        {
            var aborted = _onAborted;
            ClearQuit();
            try { if (!silentQuitAbort) aborted?.Invoke(); }
            catch (Exception ex) { DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Quit abort callback failed", ex); }
        }
        _emotes = new EmoteState();
        _emotes.SetState(_stateEmote);
        Observe(_lastNow);
    }

    private void CloseBubble(bool release = true)
    {
        var w = _bubble;
        _bubble = null;
        _bubbleFrame = null;
        if (release) _limiter.Release();
        if (w is null) return;
        try { w.Dispose(); }
        catch (Exception ex) { DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Bubble dispose failed", ex); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CloseBubble();
        ClearQuit();
    }
}

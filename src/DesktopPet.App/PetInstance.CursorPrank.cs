using DesktopPet.Core;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Prank;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>
/// The pet's side of the cursor prank (owner feedback 2026-12-11: the pet drags the cursor; it never moves on its own). The mouth
/// anchor comes from the frame on screen; the walk, jump and carry live in <see cref="PetAgent"/>. Nothing here moves the cursor.
/// </summary>
internal sealed partial class PetInstance
{
    // Mouth points per unmirrored frame (frame-local px). Frames are cached by the frame cache, so the scan runs once per frame.
    private readonly Dictionary<FrameBuffer, PxPoint?> _mouthCache = new(ReferenceEqualityComparer.Instance);

    /// <summary>True when this pet may start the prank: shown, awake, free and not being handled.</summary>
    private bool PrankUsable => _hasShown && !_vis.IsHidden && !_sleeping && !_dragging && !_drag.IsPressed && !_gliding
        && !_iconHold && !_paused && !_away.IsAway && !_disposed;

    /// <summary>
    /// The mouth of the frame on screen (physical px), also handed to the agent as an offset from its body. Null when no frame
    /// is shown or it has no solid pixels.
    /// </summary>
    internal PrankMouth? PrankMouthNow()
    {
        if (!_hasShown || _vis.IsHidden || _sleeping) return null;
        FrameBuffer raw;
        try { raw = _frames.Get(_shownAnim, _shownIndex, false, _shownScale); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentOutOfRangeException)
        {
            return null;
        }
        if (!_mouthCache.TryGetValue(raw, out var local))
        {
            if (_mouthCache.Count > 512) _mouthCache.Clear();
            local = MouthAnchor.Locate(raw.Bgra, raw.Width, raw.Height, raw.OpaqueBounds, _pack.Manifest.FacesLeft);
            _mouthCache[raw] = local;
        }
        if (local is not { } l) return null;
        var x = _shownMirror ? raw.Width - 1 - l.X : l.X;
        var p = new PxPoint(_shownPos.X + x, _shownPos.Y + l.Y);
        var left = _agent.View.FacingLeft;
        _agent.SetPrankMouth(left ? _sim.Cx - p.X : p.X - _sim.Cx, _sim.FeetY - p.Y);
        return new PrankMouth(p, Math.Max(6, _size / 10), Math.Max(48, _size));
    }

    /// <summary>Starts the walk to the cursor; false (nothing changes) when this pet cannot reach it now.</summary>
    internal bool TryBeginCursorPrank(PxPoint cursor)
    {
        if (!PrankUsable || PrankMouthNow() is not { } m) return false;
        return _agent.BeginCursorPrank(cursor.X, cursor.Y, m.GrabRadiusPx);
    }

    /// <summary>Contact: the pet grabs the cursor with a little "!" and is excited while it carries it.</summary>
    internal void OnCursorPrankCarry()
    {
        _agent.BeginPrankCarry();
        var now = _proc.Elapsed;
        _fx.ShowEmote(Emote.Exclaim, now, TimeSpan.FromSeconds(0.8));
        _expr.NoteMood(Emotion.Excited, now, ExpressionTuning.PounceExcitedFor);
        SoundPrankGrab();
    }

    /// <summary>The prank is over: a normal let-go gets a happy pose and a heart; any other end just resumes.</summary>
    internal void OnCursorPrankEnd(bool cheer)
    {
        _agent.EndCursorPrank(cheer);
        if (cheer && !_vis.IsHidden)
        {
            _fx.ShowEmote(Emote.Heart, _proc.Elapsed, TimeSpan.FromSeconds(1.5));
            SoundHappy();
        }
    }
}

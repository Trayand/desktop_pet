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
    // ADR-0012: the steady (strip mean) mouth per animation and scale, used while the cursor is carried.
    private readonly Dictionary<(string Anim, double Scale), PxPoint?> _steadyMouthCache = new();
    private HouseGuest _mouthSpecies = HouseGuest.Other;

    /// <summary>ADR-0012: the species picks the mouth band (the rabbit's ears, the penguin's flipper, the owl's wings).</summary>
    internal void SetMouthSpecies(HouseGuest species)
    {
        if (species == _mouthSpecies) return;
        _mouthSpecies = species;
        _mouthCache.Clear();
        _steadyMouthCache.Clear();
    }

    /// <summary>True when this pet may start the prank: shown, awake, free and not being handled.</summary>
    private bool PrankUsable => _hasShown && !_vis.IsHidden && !_sleeping && !_dragging && !_drag.IsPressed && !_gliding
        && !_iconHold && !_paused && !_away.IsAway && !_disposed;

    private PxPoint? FrameMouth(string anim, int index, double scale)
    {
        var raw = _frames.Get(anim, index, false, scale);
        if (_mouthCache.TryGetValue(raw, out var local)) return local;
        if (_mouthCache.Count > 512) _mouthCache.Clear();
        local = MouthAnchor.Locate(raw.Bgra, raw.Width, raw.Height, raw.OpaqueBounds, _pack.Manifest.FacesLeft,
            MouthAnchor.BandFor(_mouthSpecies));
        _mouthCache[raw] = local;
        return local;
    }

    /// <summary>
    /// The mouth of the frame on screen (physical px), also handed to the agent as an offset from its body. While the cursor is
    /// carried it is the steady mouth of the strip on screen (ADR-0012), so the head's bob does not yank the cursor. Null when no
    /// frame is shown or it has no solid pixels.
    /// </summary>
    internal PrankMouth? PrankMouthNow()
    {
        if (!_hasShown || _vis.IsHidden || _sleeping) return null;
        PxPoint? local;
        int width;
        try
        {
            width = _frames.Get(_shownAnim, _shownIndex, false, _shownScale).Width;
            // ADR-0018: during the grip the frame's own mouth is the pinned one; the steady mouth takes over after it.
            if (_agent.CursorPrank is CursorPrankStage.Carry or CursorPrankStage.CarryAir && _agent.PrankPinNeeded != PrankPin.Frame)
                local = SteadyMouth(_shownAnim, _shownScale);
            else local = FrameMouth(_shownAnim, _shownIndex, _shownScale);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentOutOfRangeException
            or KeyNotFoundException)
        {
            return null;
        }
        if (local is not { } l) return null;
        var x = _shownMirror ? width - 1 - l.X : l.X;
        var p = new PxPoint(_shownPos.X + x, _shownPos.Y + l.Y);
        var left = _agent.View.FacingLeft;
        _agent.SetPrankMouth(left ? _sim.Cx - p.X : p.X - _sim.Cx, _sim.FeetY - p.Y);
        return new PrankMouth(p, Math.Max(6, _size / 10), Math.Max(48, _size));
    }

    /// <summary>The mean mouth of a strip (frame-local, unmirrored), scanned once per strip and scale.</summary>
    private PxPoint? SteadyMouth(string anim, double scale)
    {
        var key = (anim, scale);
        if (_steadyMouthCache.TryGetValue(key, out var local)) return local;
        if (_steadyMouthCache.Count > 64) _steadyMouthCache.Clear();
        var n = _frames.FrameCount(anim);
        var all = new List<PxPoint?>(n);
        for (var i = 0; i < n; i++) all.Add(FrameMouth(anim, i, scale));
        return _steadyMouthCache[key] = MouthAnchor.Steady(all);
    }

    /// <summary>
    /// ADR-0018: where to draw the frame about to be shown. From contact on, the pet is shifted so that a pose change does not take
    /// its mouth away from the cursor; the shift eases out after the grip (<see cref="PetAgent.PrankDrawOffset"/>).
    /// </summary>
    private PxPoint PrankPinned(string anim, int index, bool mirror, PxPoint pos)
    {
        var need = _agent.PrankPinNeeded;
        if (need != PrankPin.None)
        {
            try
            {
                var local = need == PrankPin.Frame ? FrameMouth(anim, index, _scale) : SteadyMouth(anim, _scale);
                if (local is { } l)
                {
                    var x = pos.X + (mirror ? _frames.Get(anim, index, false, _scale).Width - 1 - l.X : l.X);
                    _agent.PinPrankMouth(_agent.View.FacingLeft ? _sim.Cx - x : x - _sim.Cx, _sim.FeetY - (pos.Y + l.Y));
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException
                or ArgumentOutOfRangeException or KeyNotFoundException)
            {
                // A strip that fails to decode is drawn unpinned; Show handles the fallback.
            }
        }
        var (dx, dy) = _agent.PrankDrawOffset;
        return new PxPoint(pos.X + (int)Math.Round(dx), pos.Y + (int)Math.Round(dy));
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

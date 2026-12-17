using DesktopPet.Core;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows.Prank;

namespace DesktopPet.App;

/// <summary>
/// 0.2.0 sounds: species voices and event sounds. Everything runs on the UI thread from existing handlers and the
/// existing tick; no timer, thread or wake of its own. With sounds off nothing here does any work beyond one check.
/// PlaySound is asynchronous (never blocks, never takes focus) and the newest sound wins; SoundScheduler keeps a short
/// gap between event sounds and rate-limits snores and idle calls.
/// </summary>
public sealed partial class PetController
{
    private readonly SoundScheduler _soundSched = new();
    private int _soundPetCount;

    private bool SoundsOn => !_disposed && _sound.Enabled && _sound.Volume > 0;

    private bool _soundSettingSeen, _previewAsked;

    /// <summary>0.4.1: one plain line for Settings: whether sounds are on, and if not now, why (the first reason found).</summary>
    public string SoundStatusText()
    {
        if (_disposed) return "";
        if (!_sound.Enabled) return "Sounds are off. Switch Play sounds on.";
        if (_sound.Volume <= 0) return "The volume is 0.";
        var fullscreen = _fsMonitors.Count > 0;
        foreach (var q in _pets) fullscreen |= (q._vis.Reasons & HideReason.Fullscreen) != 0;
        if (fullscreen) return "Silent for now: a full-screen app is in front.";
        if (Primary._paused || _pause.IsPaused) return "Silent for now: paused, locked or the display is off.";
        if (SessionProbe.IsRemote()) return "Silent: this is a remote desktop session.";
        return "Sounds are on. Pets make a sound when you pet them, pick them up or drop them, and sometimes on their own (a few minutes apart).";
    }

    /// <summary>0.4.1: the "Test sound" button: one short tone now, whatever the gates say. Returns the line to show.</summary>
    public string TestSound()
    {
        if (_disposed) return "";
        bool ok;
        try { ok = _sound.PlayTest(); }
        catch (Exception ex) { ReportFailure("Sound test failed", ex); ok = false; }
        LocalLog.Default.Write("INFO", ok ? "Sound test: Windows accepted the sound" : "Sound test: Windows refused the sound");
        return ok
            ? "Played a test sound. If you heard nothing, check the Windows volume mixer for this app and your output device."
            : "Windows would not play the sound. Check your output device and the Windows sound settings.";
    }

    /// <summary>0.3.1: switching "Play sounds" on answers at once, so it is clear that sound works. Silent at startup.</summary>
    private void PreviewSoundIfTurnedOn(bool wasOn)
    {
        var first = !_soundSettingSeen;
        _soundSettingSeen = true;
        if (first || wasOn || !SoundsOn) return;
        _previewAsked = true;
        try { PlayTone(PetVoices.Sound(VoiceOf(Primary), SoundCue.Welcome) ?? ToneKind.Petting); }
        finally { _previewAsked = false; }
    }

    /// <summary>
    /// The shared silence gates for every sound (the original tones included): off or volume 0, a fullscreen app in
    /// front on any monitor, the user pause, a system pause (suspend, lock, display off, session disconnect) and a
    /// remote session. The remote probe is read only when everything else is open.
    /// </summary>
    private bool SoundGateOpen()
    {
        if (!SoundsOn) return false;
        var fullscreen = _fsMonitors.Count > 0;
        foreach (var q in _pets) fullscreen |= (q._vis.Reasons & HideReason.Fullscreen) != 0; // a pet hidden for a fullscreen app
        return SoundGate.Allows(new SoundGateInputs(_sound.Enabled, _sound.Volume, fullscreen,
            UserPaused: Primary._paused, SystemPaused: _pause.IsPaused, PetHidden: false), static () => SessionProbe.IsRemote());
    }

    /// <summary>A pet event that may make a sound (petting, pick-up, landing, welcome back, prank grab, chase catch, happy).</summary>
    internal void HostPlayCue(PetInstance p, SoundCue cue)
    {
        try
        {
            if (!SoundsOn || p._vis.IsHidden || p._paused) return;
            if (PetVoices.Sound(VoiceOf(p), cue) is not { } kind) return;
            if (!SoundGateOpen() || !_soundSched.TryEvent(_proc.Elapsed)) return;
            PlayTone(kind);
        }
        catch (Exception ex) { ReportFailure("Sound failed", ex); }
    }

    private PetVoice VoiceOf(PetInstance p) => PetVoices.ForSkin(SkinNameOf(p.Id));

    /// <summary>
    /// Once per tick: an occasional quiet snore while a pet sleeps and a rare call while it is awake. The scheduler only
    /// compares times; nothing is scheduled, so a sleeping app stays asleep. Sounds off: forget all timings and return.
    /// </summary>
    private void TickSounds(TimeSpan now)
    {
        try
        {
            if (!SoundsOn)
            {
                if (!_soundSched.IsEmpty) _soundSched.Reset();
                return;
            }
            if (_pets.Count != _soundPetCount)
            {
                _soundPetCount = _pets.Count; // a pet came or went: start the timings over
                _soundSched.Reset();
            }
            foreach (var p in _pets)
            {
                var voice = VoiceOf(p);
                if (voice == PetVoice.Silent) continue; // skin packs have no voice
                var present = !p._vis.IsHidden && !p._paused;
                var asleep = p._sleeping || p._away.IsAway || p.Agent.Activity == PetActivity.Napping;
                var awake = present && !asleep && !p._dragging && !p._drag.IsPressed && !p._gliding && !p._iconHold;
                SoundCue? cue = _soundSched.TrySnore(p.Id, present && asleep, now) ? SoundCue.Snore
                    : _soundSched.TryIdleCall(p.Id, awake, now) ? SoundCue.IdleCall
                    : null;
                if (cue is { } c && PetVoices.Sound(voice, c) is { } kind && SoundGateOpen()) PlayTone(kind);
            }
        }
        catch (Exception ex) { ReportFailure("Sound failed", ex); }
    }
}

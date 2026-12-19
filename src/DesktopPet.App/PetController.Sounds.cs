using DesktopPet.Core;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;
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
    private readonly SoundSkipCounter _skipped = new();
    private int _soundPetCount;
    private int _testPresses;

    private bool SoundsOn => !_disposed && _sound.Enabled && _sound.Volume > 0;

    private bool _soundSettingSeen, _previewAsked;

    /// <summary>
    /// 0.4.1: one plain line for Settings: whether sounds are on, and if not now, why (the gate's first reason), plus
    /// (0.4.5) the output device and whether Windows has muted it. The device name is shown only, never logged.
    /// </summary>
    public string SoundStatusText()
    {
        if (_disposed) return "";
        var reason = GateReason(petHidden: AllPetsHidden);
        // Sounds off (or volume 0): leave the audio devices alone.
        var audio = reason is SoundSilence.Off or SoundSilence.VolumeZero ? null : AudioProbe.Read();
        var screens = reason == SoundSilence.FullscreenApp ? SoundStatus.ScreenNames(_monitors, FullscreenScreens()) : null;
        return SoundStatus.Text(reason, audio, screens);
    }

    /// <summary>
    /// 0.4.1: the "Test sound" button: a sound now, whatever the gates say. It is the greeting of one of the pets that
    /// are out (shown and not in the house), the next one at each press. Returns the line to show.
    /// </summary>
    public string TestSound()
    {
        if (_disposed) return "";
        bool ok;
        try
        {
            var petsOut = _pets.Where(p => !p._vis.IsHidden && !p._sleeping).Select(VoiceOf);
            ok = _sound.PlayTest(PetVoices.TestGreeting(petsOut, VoiceOf(Primary), _testPresses++));
        }
        catch (Exception ex) { ReportFailure("Sound test failed", ex); ok = false; }
        LocalLog.Default.Write("INFO", ok ? "Sound test: Windows accepted the sound" : "Sound test: Windows refused the sound");
        return SoundStatus.TestResult(ok, AudioProbe.Read());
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
    /// front on any monitor, the user pause, a system pause (suspend, lock, display off, session disconnect), a hidden
    /// pet and a remote session. The remote probe is read only when everything else is open.
    /// </summary>
    private SoundSilence GateReason(bool petHidden, bool petPaused = false)
    {
        var fullscreen = _fsMonitors.Count > 0;
        foreach (var q in _pets) fullscreen |= (q._vis.Reasons & HideReason.Fullscreen) != 0; // a pet hidden for a fullscreen app
        return SoundGate.Check(new SoundGateInputs(_sound.Enabled, _sound.Volume, fullscreen,
            UserPaused: Primary._paused || petPaused, SystemPaused: _pause.IsPaused, PetHidden: petHidden),
            static () => SessionProbe.IsRemote());
    }

    /// <summary>For a sound that is about to play: true when it may, otherwise it is counted as skipped.</summary>
    private bool SoundGateOpen()
    {
        if (!SoundsOn) return false; // off means off: nothing is counted
        var reason = GateReason(petHidden: AllPetsHidden);
        _skipped.Note(reason);
        return reason == SoundSilence.None;
    }

    /// <summary>A sound dropped because every pet is hidden. Always true, so PlayTone can return on it.</summary>
    private bool DropForHiddenPets()
    {
        if (SoundsOn) _skipped.Note(GateReason(petHidden: true)); // never reaches the remote probe
        return true;
    }

    /// <summary>
    /// How many sounds were skipped and why, so far this session (counts only). Written when the app closes, when the
    /// Windows session ends and when the logs folder is opened; nothing when there is nothing new.
    /// </summary>
    internal void LogSkippedSounds(bool closing)
    {
        if (_skipped.TakeSummary(closing) is { } line) LocalLog.Default.Write("INFO", line);
    }

    /// <summary>The monitors with a full-screen app, as the gate sees it: the current set and those of pets hidden for one.</summary>
    private HashSet<int> FullscreenScreens()
    {
        var screens = new HashSet<int>(_fsMonitors);
        foreach (var q in _pets)
            if ((q._vis.Reasons & HideReason.Fullscreen) != 0
                && MonitorLayoutMath.FindMonitorForAnchor(_monitors, new PxPoint((int)Math.Round(q._sim.Cx), (int)Math.Round(q._sim.FeetY - q._size / 2.0))) is { } m)
                screens.Add(m.Index);
        return screens;
    }

    /// <summary>A pet event that may make a sound (petting, pick-up, landing, welcome back, prank grab, chase catch, happy).</summary>
    internal void HostPlayCue(PetInstance p, SoundCue cue)
    {
        try
        {
            if (!SoundsOn) return;
            if (PetVoices.Sound(VoiceOf(p), cue) is not { } kind) return;
            var reason = GateReason(petHidden: p._vis.IsHidden, petPaused: p._paused);
            if (reason == SoundSilence.None && !_soundSched.TryEvent(_proc.Elapsed)) reason = SoundSilence.MinGap;
            _skipped.Note(reason);
            if (reason == SoundSilence.None) PlayTone(kind);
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

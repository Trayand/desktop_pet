# ADR 0017: Sound diagnostics

Status: accepted (0.4.5); the test sweep is replaced by ADR 0024

## Context
A user still hears nothing (issue 5). ADR 0013 added a Test sound button and a first reason, but the test tone was 150 ms and low (easy to miss, and a Bluetooth or HDMI device waking from idle can swallow it), the status line could not tell that Windows had muted the output device or the app, did not say which screen held the full-screen app, and a silent gate left no trace in the log.

## Decision
- The sound gate returns the reason for silence (`SoundSilence`). The status line and the skipped-sound counter both read that one decision. The full-screen gate stays global across monitors, and the remote-session probe is still read last.
- The status text is a pure Core function of the reason, the output device state and the screen names.
- A read-only Core Audio probe reads the default output device's name, its mute and volume, and the app's mute and volume in the Windows mixer, when Settings asks. No timer or notification callback; nothing is changed. It is not read while sounds are off or the volume is 0 (Test sound reads it, as the user asked for sound).
- The device name is shown in Settings only and never logged, because it can contain the user's own name.
- Skipped sounds (gate drops, hidden or paused pets, the minimum gap) are counted while sounds are on. A log line with the totals so far, counts only, is written when the app quits, when the Windows session ends and when "Open logs folder" is pressed (at most five lines that way), and only when the count changed.
- Test sound has its own tone (`ToneSynth.BuildTest`): 1 s, 300 ms leading silence, a 600 to 1500 Hz sweep at a fixed level. It is not a `ToneKind`, which is capped at 800 ms.

## Consequences
A user can see from Settings whether the app, Windows or the output device is in the way. The test tone ignores the app's volume slider, so it can be louder than the pets' sounds. Counts since the last written line are lost if the process is killed. Reading the default session's volume can create the app's entry in the Windows Volume Mixer before any sound has played. The probe runs on the UI thread, so a slow audio driver can stall the app while Settings asks; this is an accepted risk. Issue 5 stays open until someone presses Test sound and hears it.

# ADR 0013: Test sound button and a reason when sound is silent

Status: accepted (0.4.1)

## Context
A user heard no sound at all (issue 5). Generated tones are valid and Windows accepts them, so the cause could be the off-by-default switch, a silence gate (full-screen app, pause, lock, remote session), a low volume, or the output device. A refused sound also left no trace.

## Decision
Settings, Sound gets a **Test sound** button, which plays one short tone now whatever the switch or gates say, and a line saying whether sounds are on or the first reason they are silent. When Windows refuses a sound, one warning is written to the log (no content).

## Consequences
The user can tell "off", "gated" and "Windows problem" apart in one click. The root cause on the reporting PC is still unconfirmed; the test and the log line give a way to find it.

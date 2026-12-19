# ADR 0024: Test sound is a pet voice

Status: accepted

## Context
ADR 0017 gave Test sound its own synthetic sweep, 600 to 1500 Hz. The owner asked for the voice of one of the active pets instead of that sound (issue 36).

## Decision
- This replaces the sweep part of ADR 0017. The rest of that ADR stands.
- Each press plays the greeting call of one of the pets that are out (shown and not in the house), taking them in turn. Skin packs have no voice and are passed over.
- With no voiced pet out, the first pet's greeting is used; if that pet is a skin pack, the cat's.
- Kept from ADR 0017: 300 ms of leading silence, and a fixed peak of half full scale whatever the volume slider says. The pet's sound is scaled to that peak (`ToneSynth.BuildTest`).
- Unchanged: the button ignores the switch and the silence gates, and the status and log lines are the same.

## Consequences
The test sounds like the app. It is shorter than the sweep (the greeting is at most 560 ms after the silence), so it is easier to miss. A quiet voice plays louder in the test than the pet does. Each voice tested keeps a small buffer until the app quits.

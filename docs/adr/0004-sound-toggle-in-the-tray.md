# ADR 0004: Sound switch in the tray, with a preview

Status: accepted (0.3.1)

## Context
A user reported no sound at all. Sounds are off by default and the switch is only in Settings, so there was no quick way to tell whether sound was off or broken.

## Decision
Add "Play sounds" to the tray menu and play the pet's voice once when sounds are switched on. Sounds stay off by default.

## Consequences
Silence after switching on points to the volume mixer, the output device or one of the documented silence rules.

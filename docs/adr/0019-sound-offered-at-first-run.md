# ADR 0019: Sound offered at first run

Status: accepted (0.4.5)

## Context
Sounds are off by default, and a new user may never learn that pets can make them.

## Decision
The welcome window gets its own checkbox, "Let your pets make little sounds". It is not one of the tips. It shows the current setting, so it is unticked on a new install. Ticking it switches sounds on at once through the same settings path as the tray item, including the preview. Unticking switches them off.

## Consequences
A new user can choose sound without searching Settings. Sound stays off by default. The welcome window is shown only once, so existing users do not see the checkbox and their setting is not changed.

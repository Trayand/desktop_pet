# ADR 0014: Settings in tabs

Status: accepted (0.4.2)

## Context
Settings was one long page with about 40 controls; users had to scroll a lot to find anything.

## Decision
Group the same controls into seven tabs (Pets, Look, Behavior, Reactions, Sound, Pranks with the panic hotkey, General) in a fixed-size window. Each tab scrolls only if its content does not fit. No control, name, setting or behaviour changes.

## Consequences
Guard tests that pinned the old single-page order were adjusted: the order Appearance, expressive animations, Playful, Sound still holds in the file; the Pets section is now an expander that starts open, because it has a tab of its own. The tabs have not been seen on screen.

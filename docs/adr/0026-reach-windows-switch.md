# ADR 0026: The "Pets go up onto windows" switch

Status: accepted (0.8.0, slice 2 of the spec in issue #41, issue #43)

## Context
Since 0.7.0 four pets fly up to open windows (ADR 0023). Slice 5 of 0.8.0 adds window climbs for five more species. Both change what a pet does with your windows. The owner's rule is that real desktop effects are opt-in and reversible, yet ADR 0023 section 1 said "No new setting. Flying is part of these species' habits." Flying therefore has no off switch.

## Decision
This ADR supersedes the "No new setting" line in ADR 0023 section 1.

- New persisted setting `ReachWindows` (JSON `reachWindows`), on by default. It reads like the other lenient switches (`OnUnlessFalseConverter`): only a literal `false` turns it off; a missing or unreadable value means on.
- Settings window, Behavior tab, checkbox **Pets go up onto windows** (accessible name the same). It applies live: the controller keeps the value and gives it to every pet's agent each tick through `PetAgent.ReachWindows` (like `FlightsAllowed`). No restart.
- With it off:
  - `TryBeginFlight` refuses, before any random draw, so no flight starts.
  - A perched pet glides down at its next `StartNext` (the same path as an expired perch).
  - A flight in progress (`FlyUp`) turns into a glide-down from where the pet is, using the existing glide path (`EnterFalling`).
  - The window climbs of slice 5 check the same property.
- Unchanged either way: ordinary hops onto low window tops, the glide when you let go of a flyer or a flyer falls, and non-flyers' behaviour (no random numbers drawn differently).

## Consequences
- Users can keep every pet on the taskbar and on low window tops.
- A pet that is paused or hidden changes at its next tick, because the flag is read there.
- One more boolean in `settings.json`; an older file without it loads as on, so nothing changes for existing users.
- Tests: settings default, missing, unreadable and round trip; a source guard on the checkbox and its wiring; agent behaviour with the switch off and on.

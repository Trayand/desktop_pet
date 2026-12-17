# ADR 0015: Balloon house floats and pops

Status: accepted (unreleased). Supersedes the lift part of ADR 0008 (the house rising straight up while a pet sleeps inside).

## Context
The owner asked for more: the balloon house should float around the desktop, up to the top of the monitor; when any pet gets close to it, or goes in, the balloons pop and the house drops; the balloons then slowly grow back.

## Decision
Still behind the same optional **Balloon house** setting (off by default; off, the house is exactly the plain house). With it on, the house runs one cycle, held as plain state in `BalloonFlight` (Core) and drawn by `PropsHost`:

- **Floating:** a full bunch of 5 balloons. The house drifts in discrete steps: an eased glide of 1 to 3 s to a spot chosen by `BalloonDriftPlanner` (seeded, pure), then a rest of 5 to 20 s that draws nothing and asks for no frames. Spots keep the house and its balloons inside the monitor's work area (never over the taskbar, never off the monitor, at least one house size above the floor) and away from pets.
- **Popped / Falling:** a pet close by (`BalloonProximity`: about two house sizes; pets on a surface or walking home count by horizontal distance only, free-roaming or carried pets by 2D distance; only pets on the house's monitor) pops the balloons: a short pop frame and the existing bubble tone through the usual sound gates, then a gravity fall onto the surface below (floor or window top, re-snapped every step so a changed world never lets it fall through). A pet that goes in while the house is in the air (any path to `SetHouseOccupied(true)`) lands it at once; it is never drawn flying with a pet inside.
- **Regrowing:** on the ground the balloons grow back one at a time, every 40 to 60 s (about 4 minutes for all 5). Each new balloon draws one frame. A pet sleeping inside keeps the house on the ground.
- **Lifting:** with all 5 back, no pet inside and no pet right beside it, the house rises (the 1.6 s eased lift of ADR 0008) and floats again.

The house's saved spot and the pets' target (`HomeTarget`) are always on the ground: the surface under the floating house. Pets walking home approach it, which pops the house, it lands, and they go in. Dragging the floating house drops it where released like a plain house; it keeps its balloons and lifts again after a rest. A click is the usual house call. Hiding, concealment, full-screen hide and panic finish any motion at once; turning the setting off lands the house quietly. Everything is driven by the controller tick through `PropsHost.Step` and `IsAnimating`; there is no timer.

## Consequences
A resting or regrowing balloon house costs no frames; frames run only during a glide, the pop, a fall or a lift-off. Drift pauses while nothing else wakes the controller tick (for example while every pet sleeps), which is fine. The floating position is not saved: after a restart the house lifts off again from its saved ground spot. Pets wandering under a floating house will pop it, which is the intended play. Not yet seen on a real screen.

# ADR 0011: Window rest in Whole desktop mode

Status: proposed

## Context
In Whole desktop mode the pet walks over windows and never stands on them; only Taskbar and windows mode uses window tops. The owner wants a whole-desktop pet to still rest on top of open windows now and then, without bringing gravity, climbing or riding into that mode, and without costing idle CPU.

## Decision
A **window rest**, built like the icon rest:

- When a whole-desktop pet starts an ordinary walk (not a run, and only when nothing else is going on: never while held, eating, in the house, playing, on a prank, a toy or a peek, and never while frozen by fullscreen, pause, hide or lock), after the icon-rest roll it may roll a window rest (`WindowRest.DefaultChance`, 2 walks in 10). It then walks straight to a point on the top edge of an open window on its own monitor, stands there with its feet on the edge and takes an ordinary idle, sit or sleep of the usual length, then wanders on.
- The spots come from the window tops the controller already keeps for both modes (`SurfaceGeometry.TopSegments`: visible, not minimized, not cloaked, not tool or shell windows, not this process's windows, DWM extended frame bounds, cut where other windows cover them). Nothing new is read: no title, no extra enumeration, no timer, no wakeup.
- The pure planner `WindowRest.Pick` skips tops narrower than 120 art px (or the body plus margins), tops where the sprite would stick out of the work area (so a maximized window, whose top is the screen edge, and tops just under the screen top), tops on another monitor, tops nearer than a normal walk or farther than 900 art px, and spots that overlap a spot another pet claimed.
- After every window refresh (the existing debounced re-enumeration), `PetAgent.RevalidateWindowRest` checks with `WindowRest.StillHolds` that the same window's visible top still carries the whole body at that height. If not (the window moved, was resized, closed, minimized, hidden or covered there) the rest ends at the next tick and the pet carries on from where it stands; a walk towards such a spot becomes a plain wander. There is no gravity: the pet never falls or floats down.
- The pet does not follow a moving window. Following would need per-window move events for every resting pet (today only the one ridden window in Taskbar and windows mode is tracked); ending the rest is cheap and never leaves the pet wrong for long.

## Consequences
- Arrivals are logged as `window rest` with no window id, title or position.
- While a window is being dragged the pet stays where it stood until the drag ends and the refresh runs (about the usual debounce), then walks on. This has been checked by automated tests only, not on screen.
- Taskbar and windows mode is unchanged (it never asks for window rests).

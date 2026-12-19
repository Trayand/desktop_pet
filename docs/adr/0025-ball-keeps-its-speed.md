# 0025: The ball keeps its speed when the window list is read again

## Context

A thrown ball sometimes did not fly off: it dropped straight down. The window list is read again whenever a window opens, closes or moves, and the ball then froze and unfroze its simulation to find its support. Unfreezing sets the speed to zero. This hit a ball in flight, and a ball whose window list changed while it was held.

## Decision

When the ball's work area is unchanged, a ball that is in the air, or rolling on a support that still exists, only takes the new world. Its next step collides with the new surfaces. A ball whose support has gone, or whose work area changed, is placed again as before.

## Consequences

- A throw is no longer cancelled by window changes.
- A window that appears under or in front of a flying ball is met by the next step like any other surface.
- A pointer that stops before release still counts as a drop, not a throw. That is unchanged.

## Status

Accepted.

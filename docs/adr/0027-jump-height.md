# 0027: The rabbit, frog and fox jump higher

## Context

Every species jumped the same height (about 81 art px; the reach planner allows a hop up to 85 percent of that). The existing `Jump` trait only sets how often a pet jumps. Nothing made a rabbit or frog feel springy, and window tops just above hop reach were out of reach for every pet. This is slice 3 of the 0.8.0 spec (issue #41).

## Decision

`SpeciesTraits` gets a `JumpHeight` multiplier on today's height, default 1.0: rabbit 1.6, frog 1.8, fox 1.4; every other species, Neutral and Other stay at 1.0. The simulation keeps a `JumpHeightScale` (set from the trait) and scales the jump impulse by its square root, so the apex height scales by the multiplier itself. `JumpHeightPx`, `JumpTravelPx`, the reach planner and the cursor-prank and laser reach all read the pet's own simulation, so they use the species value without further change. Height still scales with pet size. Throws and bounces do not use the jump impulse and are unchanged. The existing safety net (ceiling clamp and work-area union check) still keeps a high jump inside the work area. A multiplier of exactly 1 uses the old numbers untouched, so other species behave byte for byte as before.

## Consequences

- The three species reach window tops up to about 0.85 x 1.4..1.8 of today's reach; other pets reach exactly what they did.
- A frog's hop is also longer in distance (the airtime is longer), within the existing approach limit.
- The multipliers are cautious guesses. Nobody has seen them on screen, so they may be retuned after a play test.

## Status

Accepted.

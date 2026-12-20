# ADR 0022: Six more pets

Status: accepted (0.6.0)

## Context
The second batch of new animals (issue #32): hedgehog, sheep, otter, axolotl, baby dragon and snake. One of them, the snake, has no legs.

## Decision
- Add the six as built-in packs, wired like the 0.5.0 animals (ADR 0021): own art drawn by ArtGen, own call and greeting, own sleeping head in the house, `builtin:hedgehog`, `builtin:sheep`, `builtin:otter`, `builtin:axolotl`, `builtin:dragon` and `builtin:snake`.
- Hedgehog, sheep, otter, axolotl and baby dragon use the shared pose rig (`CritterArt`). The rig gained two overridable points, the near thigh (a fleece or spines hide it) and the blush colour. The older packs render byte for byte as before.
- The snake has its own generator (`SnakeArt`): a smooth line of body with the head on an S-shaped neck. It waves to slither, coils to sit and sleep, hangs like a rope when held and winds up walls.
- Habits use only the existing `SpeciesTraits` weights (ADR 0006); there are no new mechanics. The otter's roll and the hedgehog's ball are animations only. The baby dragon has wings but does not fly. (Superseded by ADR 0023: it now flies, together with the owl, duck and goose.)
- The cursor prank uses the default mouth band for all six (ADR 0012). The snake's head is held up so that its snout is the front of the upper half, and its tongue stays in during the strips the prank uses.

## Consequences
- The installer grows by six packs.
- Saved settings keep pets by name. An older app that reads a file naming one of the new pets falls back as described in ADR 0021.
- A change to the rig now changes the art of ten pets; `Checked_in_pack_matches_the_generator` shows which.

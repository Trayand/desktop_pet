# ADR 0021: Five more pets, and pictures in the pet picker

Status: accepted (0.5.0)

## Context
Users want more animals (issue #31). With eighteen pets a list of names alone is hard to choose from.

## Decision
- Add the fox, red panda, panda, monkey and capybara as built-in packs, wired like the 0.4.0 animals (ADR 0005): own art drawn by ArtGen, own call and greeting, own sleeping head in the house, `builtin:fox`, `builtin:redpanda`, `builtin:panda`, `builtin:monkey` and `builtin:capybara`.
- The five are all four-legged, so their art shares one pose rig (`CritterArt`); each species file holds its colours, shape, ears, tail, markings, food and signature moves. The older generators are untouched.
- Habits use only the existing `SpeciesTraits` weights (ADR 0006): the fox runs and pounces, the red panda climbs and naps, the panda sits and sleeps, the monkey climbs and jumps most, the capybara mostly sits.
- The cursor prank uses the default mouth band for all five (ADR 0012): the muzzle is the front-most thing in the upper half.
- Both pet pickers in Settings show the first idle frame beside each name, for built-in pets and custom skins. A picture is read only when a row is drawn and then cached, so startup and idle time are unchanged.

## Consequences
- The installer grows by five packs.
- Saved settings keep pets by name, not by number. A 0.4.x app that reads a file naming one of the new pets does not know the name: the first pet falls back to the cat and an added pet to the first pet's choice.
- A change to the rig changes the art of all five.

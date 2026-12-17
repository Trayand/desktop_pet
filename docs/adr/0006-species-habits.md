# ADR 0006: Species have their own habits

Status: accepted (0.4.0)

## Context
New animals that only look different would behave like the old ones.

## Decision
A small table (`SpeciesTraits`) scales walking pace and the weights for running, sitting, sleeping, jumping and climbing. The turtle never runs or jumps on its own, the rabbit and frog jump a lot, the owl sleeps mostly by day. The five older pets and custom skins stay neutral.

## Consequences
Habits change weights only, so no new states or timers. A custom skin cannot set them.

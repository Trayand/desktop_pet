# ADR 0002: The house and the food bowl can be hidden

Status: accepted (0.3.1)

## Context
Users want to keep the pet but not the props on their desktop.

## Decision
Two settings, both on by default. A hidden bowl still appears while it holds food. A hidden prop gives the pets no target, so hungry pets do not wait by it and tired pets nap where they are.

## Consequences
"Feed the pet" keeps working with the bowl hidden. A pet asleep in the house wakes when the house is hidden.

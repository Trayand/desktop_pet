# ADR 0008: Balloon house

Status: accepted (0.4.0); the lift part is superseded by ADR 0015 (the house floats, pops and regrows).

## Context
A user asked for a house that flies with balloons.

## Decision
An optional setting, off by default: while a pet sleeps inside, the house rises on balloons; it lands when the pet wakes. The house's spot on the ground does not move, so pets reach it as before. No bobbing.

## Consequences
A floating house costs no CPU after the 1.6 second rise. A flying house that wanders or carries an awake pet is left for later.

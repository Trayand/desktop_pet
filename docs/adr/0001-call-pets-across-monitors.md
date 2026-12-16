# ADR 0001: A called pet comes over from another monitor

Status: accepted (0.3.1)

## Context
With two monitors, clicking the house did nothing when the pet was on the other one. In Whole desktop mode a pet stays inside its monitor's work area; on the taskbar it cannot reach a floor at another height.

## Decision
When the house is clicked or food is put out and no pet can walk there, the pet is placed at the edge of that monitor facing where it was, and runs the rest of the way. A pet already on the right monitor is preferred. Side-by-side monitors with floors in line are walked over as before.

## Consequences
The pet visibly pops in at the screen edge instead of walking across the whole other screen. Pets still do not wander between monitors on their own.

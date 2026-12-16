# ADR 0007: Up to five pets

Status: accepted (0.4.0)

## Context
Users found three pets too few.

## Decision
Raise the limit from 3 to 5, the existing hard ceiling. The shared frame-memory cap goes from 96 to 160 MiB so five pets still get 32 MiB each and large pets do not re-decode frames.

## Consequences
Idle CPU and memory with five pets have not been measured on a real desktop. Frame memory is shared across pets by the existing budget. If five proves heavy, lower the limit again.

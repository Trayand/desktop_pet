# ADR 0003: "Restart to update" in the tray

Status: accepted (0.3.1)

## Context
Updates download quietly and install on quit. A pet that is never quit never updates.

## Decision
When a download is ready, the tray menu offers "Restart to update". The app still never restarts on its own and shows no pop-up.

## Consequences
The user stays in control of when the restart happens.

# ADR 0010: Right-click shows the name

Status: accepted (0.4.0)

## Context
Pets have names (renamed in Settings, or "Pet 2" and so on), but nothing on the desktop shows them. With up to five pets it is hard to tell which one is which. The pet window ignored the right mouse button.

## Decision
A right-click on a pet shows that pet's name in a speech bubble for the normal bubble time (3 seconds), then it hides itself. It is a direct user action, so it shows even when routine bubbles are turned off, replaces a routine bubble, and ignores the 20 second routine limit. It does not show while the pet is hidden, paused, being dragged, or during a full-screen app, and it never replaces the Bye/Stay prompt. The right click takes no mouse capture, starts no drag, plays no reaction or sound and does not open the tray menu. The name is cleaned with the existing name rules (control characters removed, 24 characters at most) before it is drawn, drawn fresh each time (not cached), and never written to the log.

The bubble text table stays fixed ASCII; the name bubble is the one place that draws free text, through a single method that sanitises its input.

## Consequences
Names with non-ASCII letters render with the system font. Not seen on screen by the owner yet.

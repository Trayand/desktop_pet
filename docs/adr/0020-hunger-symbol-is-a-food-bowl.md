# ADR 0020: The hunger symbol is a food bowl

Status: accepted (0.4.5)

## Context
A hungry pet shows a small 5x5 symbol above it. It was a blue drop, which reads as water or sweat instead of hunger (issue #22).

## Decision
The symbol is a food bowl with two pieces of food, in warm orange (RGB 230, 140, 40). The rows are `01010 / 00000 / 11111 / 11111 / 01110`. It stays a hard-coded glyph like the other symbols: no new assets and no new windows.

## Consequences
The symbol says "feed me" and differs in shape from the heart and the exclamation mark. Orange is closer in colour to them than blue was, so shape carries the difference. Skin packs are unaffected. It is checked by automated tests only; nobody has seen it on screen yet.

# ADR 0018: Hold the mouth at the grab

Status: accepted (0.4.5)

## Context
ADR 0012 left one visible limit: at the grab the pose can switch (in a jump, crouch to flight; from a wait, idle to run). The mouth moved up to about 48 px in one frame, while the cursor follows at most 12 px per tick, so it trailed outside the mouth for several ticks (issue #14).

Keeping the contact frame on screen for the grip would only delay the same jump by 0.15 s. In the whole-desktop mode a pet grabbing at a run also kept sliding for a moment, about 15 px in the first tick on a large rabbit.

## Decision
- **The pet moves, not the cursor.** From contact, the pet is drawn shifted so that the mouth of the new pose sits where the mouth met the cursor. The shift changes only the drawing position; the simulation, floor and saved position are untouched.
- **Grip.** For the 0.15 s grip the shift is taken from each drawn frame, so the drawn mouth stays on the cursor. After it, the cursor rides the strip's steady mouth as before.
- **Ease out.** After the grip the shift shrinks at 45 px per second, slow enough that the walk plus the ease stays within one 12 px cursor step. The ease goes on after the prank ends, normal let-go or not, until the shift is zero; the loop keeps drawing the pet while it does.
- **Drop at once.** A pick-up or press, a freeze or hide, a pause, sleep, an icon visit, a reset, or a change of movement mode or scale clears the shift, so dragging and placing stay lined up.
- **Stop on the spot.** At the grab a grounded pet drops any remaining slide.

The cursor still never moves before contact, and its step limit and escape routes are unchanged.

## Consequences
The visual-match test now requires the reported and the drawn mouth to move at most 12 px at the contact tick, for every pack, scale and tick length in the simulation. The multi-tick allowance is left only for later strip changes, such as the walk after a landing. The penguin safe miss is unchanged.

Honest limits:
- While the shift eases out, a grounded pet can stand up to about 48 px above or below its floor, for up to about a second. A grab from the floor with a lower new pose draws the feet over the taskbar.
- Where the shift is dropped at once, the pet moves to its body position in one frame.
- Later strip changes can still leave the cursor a few ticks behind, as in ADR 0012.
- Not seen on screen: how the shifted pet looks, and real cursor and DWM timing.

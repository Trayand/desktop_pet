# ADR 0012: Cursor prank matches the picture

Status: accepted (0.4.0)

## Context
The owner asked that the cursor prank always match what is on screen: the pet itself drags the cursor, and the cursor never jumps on its own. An audit with all 13 built-in packs (real PNG strips, every species, scales 100 % to 300 %, 16 ms and 33 ms ticks) found these problems:

- **Wrong mouth.** The mouth finder took the front-most opaque pixel in the head band. That pixel was often not on the face: the hamster's loose whisker strokes 4 art px ahead of the nose (about 12 px at 300 %), a sparkle 9 art px off the elephant's body in `idle_excited`, the rabbit's ear tip on walk/run frame 4 (a jump of about 20 art px between frames), the owl's wing tip, the penguin's flipper, and the "Zz" of the sleep strips. The mean row could also land in an empty notch (an open jaw).
- **Head bob.** Even with the right mouth, the head moves up to 15 to 30 px between frames of a walk or run on a large pet (dog `run_a` 15 px at 150 %, 30 px at 300 %; frog walk 24 px at 225 %). The cursor moves at most 12 px per tick (`CursorGrabMachine.PullStepPx`), so it fell behind and the grip was lost.
- **Carry too fast.** Carry speed is 130 art px/s × scale × species speed. A rabbit at 225 % moves 366 px/s (12.1 px per 33 ms tick), a cat at 300 % 390 px/s (12.9 px), faster than the cursor may follow.
- **Jump grab.** After a grab in the air the pet kept rising and then fell under full gravity, 15 to 33 px per tick, so the cursor trailed it.

The timing was fine: the mouth is read from the frame that was just presented, in the same loop pass as the cursor move.

## Decision
- **Mouth on the body.** The finder keeps only the largest connected body (8-connected, alpha ≥ 96); the band is measured on that body. Species with ears, wings or flippers ahead of the face get their own band: rabbit 0.30 to 0.60, elephant 0.30 to 0.55, penguin 0 to 0.40, owl 0.15 to 0.45 with only the head crown's columns. A mean that falls off the body snaps to the nearest body pixel of the muzzle.
- **Steady mouth during the carry.** While the pet carries the cursor, the cursor rides the strip's mean mouth (mean over its frames), so the body's walk moves it smoothly and the head bobs around it.
- **Carry speed cap.** The carry is at most 9 px per 33 ms (about 273 px/s) on screen, below the 12 px step.
- **Grip pause.** After the grab the pet holds still in its run pose for 0.15 s, so the cursor settles in the mouth before the walk.
- **Mid-air catch.** A grab in the air stops the rise; while carrying in the air, the pet's fall and side speed are capped at the same 9 px per 33 ms.

The cursor still never moves before contact, the prank stays opt-in, and all escape routes are unchanged.

## Consequences
New tests: every pack's every frame puts the mouth on the body; walk and run frames do not leap more than 12 art px; a simulated carry for every pack, scale and tick checks no cursor move before contact, a contact gap within grab radius + 12 px, a mouth step of at most 12 px per tick, no lost grip, and the cursor within max(10, 9 × scale) px of the drawn snout.

Honest limits:
- At the grab, the pose can switch (crouch to flight in a jump) by up to about 48 px; the cursor follows in at most five 12 px steps.
- During the carry the drawn head bobs around the cursor by up to 9 art px.
- The penguin on the taskbar with expressive animations at 100 % to 150 % often cannot get its mouth close enough (its poses vary more than the 6 to 9 px grab radius) and gives up. The cursor is never moved in that case.
- A user skin without a species uses the default band.
- Not seen on screen: real cursor and DWM timing, a carry that crosses monitors with different DPI, and how the grip pause and the steady mouth look.

# Changelog

All notable changes to Desktop Pet are recorded here. Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Each release groups its changes by feature area (newest first); changes not yet released are under *Unreleased*.

## [Unreleased]

## [0.8.0] - 2026-12-25

### Added
- Settings, Behavior: **Pets go up onto windows** (on by default; saved as `reachWindows`, a missing or unreadable value means on). Off stops flights, sends a pet resting on a window gliding down at its next choice, and turns a flight in progress into a glide; hops onto low window tops and the glide when you let go of a flyer are unchanged. Later window climbs follow the same switch (ADR 0026).
- **Climbing windows:** the cat, gecko, monkey, red panda and snake now and then walk to the side of an open window, climb the outside of it and step onto its top, and let go and fall if the window moves, closes or gets covered. Follows the **Pets go up onto windows** switch; Taskbar and windows only; not seen on screen yet (ADR 0029).

### Changed
- The rabbit, frog and fox jump higher than other pets (about 1.6, 1.8 and 1.4 times), so they can hop onto window tops the others cannot reach. Every other pet jumps exactly as before (ADR 0027). These heights have not been seen on screen yet.
- Flying pets fly up to the top of the window you are working in to watch you: when a hop cannot reach its top edge, the owl, baby dragon, duck or goose flies up, sits on the edge for the peek and glides down afterwards. Off with **Pets go up onto windows**; then, or if the spot fails, the pet looks up from below as before (ADR 0028).

## [0.7.0] - 2026-12-19

### Added
- **Flying:** the owl, baby dragon, duck and goose fly up to the top of an open window, rest or play there, and glide back down (ADR 0023). They also glide instead of dropping when you let go of them slowly; a hard throw still tumbles.

## [0.6.1] - 2026-12-19

### Changed
- Settings, Sound: **Test sound** now plays the voice of one of your pets, taking them in turn (ADR 0024).

### Fixed
- A thrown ball no longer drops straight down when a window opens, closes or moves around the throw (ADR 0025).

## [0.6.0] - 2026-12-19

### Added
- Six new pets: **hedgehog, sheep, otter, axolotl, baby dragon and snake**, each with its own voice and habits (ADR 0022).

## [0.5.0] - 2026-12-19

### Added
- Five new pets: **fox, red panda, panda, monkey and capybara**, each with its own voice and habits (ADR 0021).
- Settings: the pet lists show a small picture of each pet beside its name.

## [0.4.5] - 2026-12-19

### Added
- The welcome window on first start has a **Let your pets make little sounds** checkbox (ADR 0019).

### Changed
- Settings, Sound: **Test sound** now plays a longer, clearer tone, and the log records why sounds were skipped (ADR 0017).
- The hunger symbol above a pet is now a food bowl instead of a blue shape that looked like a water drop (ADR 0020).

### Fixed
- Cursor prank: the cursor stays in the pet's mouth from the moment of the grab. To do this, a pet may sit slightly above or below its floor for about a second (ADR 0018).
- The usage guide names the correct Settings tabs.

## [0.4.4] - 2026-12-19

### Added
- Settings, General, Updates: a **Restart to update** button appears once an update is downloaded, so you can finish it without quitting and starting over (ADR 0016).

## [0.4.3] - 2026-12-18

### Changed
- **Balloon house** (Settings, Look; off by default) now floats around the desktop on five balloons; a pet that comes close or goes in pops them and the house drops, and the balloons slowly grow back before it floats again (ADR 0015).

## [0.4.2] - 2026-12-18

### Changed
- Settings is now split into seven tabs (Pets, Look, Behavior, Reactions, Sound, Pranks, General) instead of one long scrolling page.

## [0.4.1] - 2026-12-17

### Added
- Settings, Sound: a **Test sound** button and a line that says whether sounds are on or why they are silent right now (off, volume 0, full-screen app, pause or lock, remote session). A refused sound is logged once.

## [0.4.0] - 2026-12-17

### Added
- **Right-click a pet to see its name** in a speech bubble (shown even when bubbles are off; not during full-screen apps or pause).
- Eight new pets: **pig, elephant, turtle, duck, rabbit, frog, penguin and owl**, each with its own voice and habits (the turtle is slow and never jumps, the rabbit and frog jump a lot, the owl sleeps by day).
- **Balloon house** (Settings, Appearance; off by default): the house floats while a pet sleeps inside.
- Whole desktop mode: now and then a pet walks to the top edge of an open window and rests there, standing on it, then wanders on.

### Changed
- You can have up to five pets (was three). CPU and memory use with five have not been measured.

### Fixed
- Cursor prank: the cursor now stays in the pet's mouth for every pet, at every size. The mouth is found on the pet's own body (no longer on whiskers, sparkles, ears, wings or flippers), the pet pauses briefly as it grabs, never carries the cursor faster than it may move, and a cursor caught mid-jump floats down with the pet instead of being dragged behind it.

## [0.3.1] - 2026-12-16

### Added
- Settings, Appearance: **Show the house** and **Show the food bowl** (both on by default). A hidden bowl still appears while it holds food; a pet cannot sleep in a hidden house.
- Tray: **Play sounds** can be switched on and off; switching it on plays the pet's voice once, so you know sound works.
- Tray: **Restart to update** appears when a new version has been downloaded.

### Changed
- A single pet can be renamed.
- Added pets can be the built-in cat.

### Fixed
- With two monitors, clicking the house (or putting food out) now brings a pet over from the other monitor.

## [0.3.0] - 2026-12-12

### Project page

#### Added
- README: a lineup of the five pets and an illustrated desktop scene near the top, a download link to the latest release and a short "What it does" list. Both images are generated from the real pet frames by the in-repo ArtGen tool (`--readme-art docs/images`); the window and taskbar in the scene are plain drawn shapes.
- GitHub issue forms for bug reports (app and Windows version, where the pet walks, which pets, steps, what happened and what you expected, where the logs are) and feature requests; security reports are pointed to private vulnerability reporting (SECURITY.md).

### Pets play together

Verified by automated tests only (planner, per-game state machines, bowl sharing, agent moves and source guards). It has not been seen on screen, and the idle CPU script could not give a result (the pet windows were hidden behind a full-screen or maximized window during the run). It adds no timer or wakeup of its own.

#### Added
- New setting **Pets play together** (Settings, Appearance, under Expressive animations; on by default, greyed out and inactive while Expressive animations is off; saved as `petsPlayTogether`, a missing or unreadable value means on). Nothing runs with one pet.
- Two awake, idle pets that are fairly close (same floor in Taskbar and windows mode) now and then play, at most once every 2 minutes per pair: **tag** (chase, catch, swap roles twice, then rest facing each other), a **play-fight** (meet, wiggle and bounce, run apart; a goose always wins), **grooming** (one licks the other, which looks happy; the cat grooms most, the hamster and the gecko are groomed most) and a **cuddle nap** (a sleepy pet lies down beside a pet sleeping where it is). The dog starts tag and play-fights most often; skin packs are neutral.
- **Bowl sharing**: a second hungry pet eats beside the first instead of waiting. The goose eats first but still shares.
- Calm keeps only grooming, the cuddle nap and bowl sharing. Nothing runs while a pet is held, eating, in the house, climbing, peeking or reading-napping, mid-prank, during full-screen apps, pause, hide or lock.
- A suppression input (`PetController.PetPlaySuppressed`) stops all of it while set, for example while a toy is out.

#### Changed
- While Pets play together is on, tag replaces the old one-way chase between pets. With it off (or Expressive animations off) the old chase works as before.

#### Not included
- Riding (a hamster or gecko on a dog's or goose's back) was left out: every pet is drawn at the same size, so the rider would be as big as the carrier.

### Toys

Verified by automated tests only (ball physics in both movement modes, monitor confinement, the 5-minute ball expiry, the fetch race/carry/drop rules, laser chase targeting and its 60-second timeout, the 3-an-hour treat limit on a fake clock, the pet's toy moves, and source guards for the safety wiring). Not seen on screen by a person. With no toy out the toys add no timer and no wakeup.

#### Added
- Tray menu: **Throw a ball**, **Laser pointer** (checked while on), **Give a treat** and **Put toys away**. No Settings switch.
- Ball: appears next to a pet and pops up; drag and throw it like the pet. It bounces on the taskbar and window tops (Taskbar and windows) or slides and bounces off the screen edges (Whole desktop), and stays on the monitor it was thrown on. Pets on that monitor race for it; the first picks it up in its mouth, carries it back toward the cursor and drops it; the others chase a little, then give up. Untouched for 5 minutes, it disappears. Only the ball's own pixels catch the mouse.
- Laser pointer: a small red dot follows the cursor smoothly with a small offset; it never catches clicks, never moves the real cursor and never starts the cursor prank. Pets chase and pounce (taskbar: run under it and jump when in reach). Off after 60 seconds, on the tray item again, or with the panic hotkey.
- Treats: one drops from the top of the screen to the hungriest free pet, which catches and eats it, looks happy and gets a little less hungry. At most 3 an hour, then the item reads "Give a treat (full for now)". Treats do not fill the bowl.
- Sounds (with Play sounds on): a soft squeak for a hard ball bounce or catch, a crunch for a treat, a tiny chirp for a laser pounce. Samples are in `artifacts/sounds/`.
- Safety: toys hide during full-screen apps and pause; panic and Hide pet put them all away; pranks, the window peek and the reading nap wait while a toy is out; `ToysActive` lets pet-to-pet play hold off.

## [0.2.0] - 2026-12-11

React to how you work, sounds for every built-in pet, and a new goose. Unsigned beta.

### React to how you work (2026-12-11)

Verified by automated tests only. The idle CPU script was not run for it yet (another copy of the app was running), and it has not been seen on screen by a person. It adds no timer or wakeup of its own: it reuses the existing input poll.

#### Added
- New setting **React to how you work** (Settings, Appearance, under Expressive animations; on by default, greyed out and inactive while Expressive animations is off; saved as `reactToWork`, a missing or unreadable value means on).
- Peek: now and then the pet that has rested longest walks to the window in front and sits on its top edge, glancing down; when it cannot get up there (maximized, too high) it sits below the window's centre and looks up; in Whole desktop mode it settles just outside the window's top-left corner. One pet at a time, at most once per window every 5 minutes, at least 2 minutes apart, and only after the window has stayed in front for about 20 seconds, so Alt-Tabbing never makes it chase.
- Busy burst: input in 70 percent or more of the seconds over about 45 seconds makes every awake pet excited with a "!" (at most every 10 minutes); a busy stretch of 2 minutes or more ends with a little cheer (at most every 15 minutes).
- Reading: the same window for 8 minutes with sparse input makes one resting pet nap where it is for about 3 minutes; a busy burst, the away nap and the usual interactions wake it.
- Break reminder: after about an hour without a 5-minute break every awake pet yawns and stretches with a "zzz", once, then not again for 2 hours. No pop-ups or notifications.
- Calm runs only the peek and the break reminder. Nothing runs during full-screen apps, pause, hide or lock.
- PRIVACY.md: the app also reads how long the same window has been in front and whether any input happened in each second (from the last-input timestamp it already reads); nothing new is stored or logged. No titles or program names are read.

### Sounds

Covered by automated tests (every sound renders a valid, short WAV whose loudness follows the volume; species mapping; rate limits on a fake clock; silence gates; source guards). Nobody has listened to the sounds on real speakers yet; listening samples of every species and event are rendered to `artifacts/sounds/` with a README.

#### Added
- One voice per built-in pet, all synthesised in code (chiptune-style, no recorded audio, no new dependency): the cat meows and purrs, the hamster squeaks, the dog woofs (small and friendly), the gecko chirps and the goose honks. The goose voice is ready for the `builtin:goose` skin. Skin packs have no voice.
- New sounds: a squeak when you pick the pet up, a soft thud when it lands (louder and longer for a hard landing; tiny hops are silent), a species greeting when you come back from away, a "got it!" blip when the cursor prank grabs the cursor, a "boing" when the cursor chase ends in a pounce, an occasional quiet snore while asleep (about one every 20-40 s), the goose's honk on its happy heart, and a rare species call while awake (at most once every 5 minutes per pet, never two pets within the same minute). Petting now purrs for the cat and honks for the goose.
- No footsteps.

#### Changed
- Every sound, the original petting, eating and bubble tones included, is now silent while a fullscreen app is in front, while paused, while the PC is locked or asleep, and in a remote desktop session. Sounds closer than 0.3 s apart are dropped; a newer sound replaces one still playing.
- Sound buffers are built on first use instead of at start-up.

#### Unchanged
- Sounds stay **off by default**; the existing **Play sounds** switch and **Volume** slider control everything (no per-sound switches, no settings file change). No timer or thread was added: snores and calls are checked on ticks that already run, and nothing runs when sounds are off. The original three tones are byte-for-byte the same.

### New pet: goose (2026-12-11)

Checked on rendered preview sheets and by automated tests; not yet seen on screen.

#### Added
- A fifth built-in pet: a white domestic **goose** with a round body, a long curved neck, an orange beak and orange webbed feet, a small dark eye and a cheeky look. Pick it in Settings, **Skin** (**Goose (built-in)**, after the cat, hamster, dog and gecko) or per pet in the **Pets** section. Settings store it as `builtin:goose`.
- A full pack with the same 32 animations as the cat (`assets/builtin-pack-goose`), drawn by the in-repo ArtGen tool in the same style. It waddles from side to side; its happy move is a honk with the neck stretched forward and the beak open, and when excited it honks and flaps both wings. It hisses with its neck low when grumpy, ruffles its feathers, preens, sleeps with its head tucked under a wing or its neck curled on its back, pecks up corn when it eats, spreads its wings when it jumps or is thrown (no spin) and flaps up walls with its feet paddling.
- When the cursor prank is on, the goose grabs the cursor with the tip of its beak.
- The house shows the sleeping goose's neck and head in the doorway.

## [0.1.0] - 2026-12-11

The first public version, published on GitHub as an unsigned beta through the manual beta workflow. The signed release pipeline has not been run yet. A clean-machine install and uninstall are unverified.

### Added
- Per-user installer (`DesktopPet-win-Setup.exe`, built with Velopack): no administrator prompt, Start Menu shortcut only.
- Automatic updates: on by default, checked in the background from one fixed HTTPS GitHub release page, downloaded quietly and installed when you quit. Settings has **Check for updates automatically**, a status line and **Check now**. The project's README and PRIVACY.md say what the check sends (GitHub sees the requesting IP address, nothing else).
- Logs: **Open logs folder** in Settings; the Windows profile path is replaced by `%USERPROFILE%` in logs; control characters in user-controlled text are removed. No crash dumps and no telemetry.
- Code signing: release pipeline for SignPath Foundation signing (two stages, owner approval each time), a signature gate script, and a 24-hour idle soak script.
- Uninstall cleanup: removes settings, state, backups, logs and the start-with-Windows entries. Your own skin packs in `%APPDATA%\DesktopPet\skins` are kept.
- Documents: README, SECURITY.md, PRIVACY.md, THIRD-PARTY-NOTICES.md, release checklist.

### Changed
- Start with Windows now points at the installed `current\DesktopPet.exe` and is removed on uninstall.

### Known issues
- See the Known issues under Unreleased below (the `phase5-smoke` and `fullscreen-smoke` failures must be resolved or accepted in writing by the owner before publishing).
- Native crashes are not logged. The staged Windows signature check of downloaded updates is not done in this version.

Everything in 0.1.0, by feature:

### Cursor prank: the pet carries the cursor (2026-12-11)

Verified by automated tests, including an end-to-end run on every built-in pet's art with an in-memory cursor. One live run on the real cursor in whole-desktop mode: the cursor stayed still until contact, then followed the mouth. Taskbar mode is covered by tests only.

#### Changed
- The cursor prank no longer pulls the cursor across the screen toward the pet. The pet now walks to the cursor first (on the taskbar and windows it can jump straight up to a cursor just above its head; on the whole desktop it walks straight to it), grabs it in its mouth only when the cursor is right at the front of its head, runs a few body lengths with the cursor stuck to its mouth, then lets go with a happy pose and a heart. The cursor is never moved before the grab; a cursor the pet cannot reach means no prank.
- The consent window describes the new behaviour ("walk up to your mouse cursor, grab it in my mouth and carry it a short way").

#### Unchanged
- Every safety rule: off by default, consent first, at least 10 seconds idle, at most 2 seconds holding the cursor, released at once by any mouse movement, key or button, the panic hotkey, Pause, fullscreen, lock, hide or quitting. No input hook and no cursor confinement.

### Where your pet walks: whole desktop mode (2026-12-11)

Verified by automated tests, the idle CPU script and `scripts/free-roam-smoke.ps1` (window positions sampled on screen); not yet watched by a person.

#### Added
- Settings, Appearance, **Where your pet walks**: **Taskbar and windows** (the existing behaviour, still the default and unchanged) or **Whole desktop**. Saved as `"movement"` in `settings.json` (`"taskbar"` or `"desktop"`; missing or unknown means taskbar). Applies to every pet at once, without a restart.
- Whole desktop: no gravity; the pet walks in straight lines to random spots inside the usable area of its monitor (never over the taskbar) and rests, sits, sleeps and fidgets wherever it is. It walks over windows instead of on them: no climbing, jumping, window riding or falling. Same art (walk and run clips, facing left or right).
- Whole desktop: a dropped pet stays where you let go; a thrown pet slides, bounces softly off the screen edges and stops, without a landing impact. The cursor chase and pets chasing each other go straight toward the target in 2D. The pet walks to the bowl and the house wherever they are on its monitor.
- Switching modes while running: from Whole desktop to Taskbar and windows a pet off the floor falls to the floor below; the other way the pet stays exactly where it is and stops any climb or jump.
- `scripts/measure-idle-cpu.ps1 -Movement taskbar|desktop` measures idle CPU in either mode.
- Whole desktop: now and then (about 3 walks in 10) the pet walks to a desktop icon near it on the same monitor and rests on it with its usual idle, sit or sleep, then wanders on. Read-only (icon positions only; it never moves, selects or opens an icon), not a prank, no confirmation needed. Skipped when icons are hidden or unreadable or the pet would stick out over the taskbar or a screen edge; two pets never share an icon; positions are read at most every 30 seconds and only when a walk heads for an icon. The log says `icon rest` (no icon name or position).
- `scripts/free-roam-smoke.ps1 [-Movement desktop|taskbar]`: on-screen smoke that samples the pet window for 150 s and checks it never leaves the work area (or, in taskbar mode, never reaches over the taskbar), walks up and down and sideways in Whole desktop mode, does not jitter and is not stuck in a corner.

#### Changed
- Whole desktop: walks are never steeper than about 70 degrees (was about 80), and a walk planned into the screen edge the pet already touches heads back into the room instead of sliding straight up or down along that edge.
- Whole desktop: a mostly vertical walk or chase keeps the facing the pet already had instead of turning for a small sideways drift (as this guide already described); walks to the bowl, the house or an icon play spot still face that thing.

#### Unchanged
- Every prank safety rule. Icon play and pranks work in both modes; in Whole desktop mode icon play still uses icons above the pet, and the pet stays on the icon spot afterwards instead of dropping.

### New pet: gecko (2026-12-11)

Checked on rendered preview sheets and by automated tests; not yet seen on screen.

#### Added
- A fourth built-in pet: a yellow, brown-spotted leopard **gecko** with a big round head, large dark eyes and a wide, upturned smile. Pick it in Settings, **Skin** (**Gecko (built-in)**, after the cat, hamster and dog) or per pet in the **Pets** section. Settings store it as `builtin:gecko`.
- A full pack with the same 32 animations as the cat (`assets/builtin-pack-gecko`), drawn by the in-repo ArtGen tool in the same style. Its happy move is a grin with a wagging, curling tail; it licks its own eye, does push-ups when excited, waves its tail when scared, basks on its front legs, sleeps sprawled or curled with its tail round its front, catches a mealworm when it eats, splays out when thrown (no spin) and climbs flat against the wall.
- The house shows the sleeping gecko's smiling head in the doorway.

### New pets: hamster and dog (2026-12-11)

Checked on rendered preview sheets and by automated tests; not yet seen on screen.

#### Added
- Two new built-in pets next to the calico cat: a golden Syrian **hamster** and a small shiba-like **dog**. Pick them in Settings, **Skin** (now **Cat (built-in)**, **Hamster (built-in)**, **Dog (built-in)**, then your own skins), or per pet in the **Pets** section, so a cat, a hamster and a dog can be out together.
- Both are full packs with the same 32 animations as the cat (`assets/builtin-pack-hamster`, `assets/builtin-pack-dog`), drawn by the in-repo ArtGen tool in the cat's style. The hamster's happy move is stuffing its cheek pouches; it hops low instead of leaping, washes its face and sleeps flat. The dog's happy move is a tail wag with a hop; it play-bows, scratches its ear and sleeps curled up.
- They are installed with the app and read in place; nothing is copied to your skins folder. Settings store them as `builtin:hamster` and `builtin:dog`, names a skin folder can never have. If one is missing from an install the cat is used, with a notice.

#### Changed
- The default pet's entry in the Skin list is now called **Cat (built-in)** (was "Built-in pet"); the added-pet hint now reads "Added pets cannot switch back to the built-in cat."

### Still pose while holding on a wall (2026-12-11)

#### Fixed
- When the pet climbs a wall to chase the cursor and holds still at the cursor's height, it now shows a still clinging pose instead of moving its paws in place. It steps again as soon as it climbs up or down.

### Pranks show up when you step away (2026-12-11)

#### Fixed
- Turning the pranks on and using the pet for ten minutes could show nothing: the cursor and window pranks fired once at the first idle moment (often while Settings was still open, and the window nudge was only 4 pixels), then waited 20 to 30 minutes; the icon prank waited 10 minutes after every launch and then read a desktop state that was only refreshed by icon play.
- A prank you turn on now waits a short warm-up (45 s Chaotic, 90 s Normal, 3 min Calm) and then fires the next time you leave the PC alone for 10 seconds. Repeat waits are shorter (Normal: icons 8, cursor 10, windows 6 minutes; Calm twice that; Chaotic 4, 5 and 3 minutes), with at least the warm-up time between any two pranks.
- The window nudge is now 12 pixels, so you can see it.
- The icon prank reads the desktop itself (at most every 10 seconds, only while you are idle) instead of waiting for icon play.
- The status line under each prank says plainly what it waits for ("Waiting: you're using the PC", "On: next prank in about 4 min", "Off: desktop icons snap to a grid ...") and updates while Settings is open. The log records each change of a prank's reason once, including why a prank could not start (for example no window it may nudge because every window is maximized).

#### Changed
- Every safety rule stays: consent per prank, the panic hotkey, pause, fullscreen, lock, remote session, administrator window in front, and the Auto arrange / Align to grid skip.

### Finer pet size (2026-12-11)

#### Changed
- Pet size in Settings is now a slider from 50% to 150% in steps of 10 (default 100%), with a "Pet size: N%" label. The new size applies when you let go of the slider or use the arrow keys. At normal display scaling the pet is 64 pixels at 100% and 32 pixels at 50%; the house and bowl follow the same size.
- A saved size outside the range snaps to the nearest step: 200% (the old largest choice) becomes 150%, anything below 50% becomes 50%, and an exact tie goes to the smaller size.
- Display scaling is still snapped to a whole number when it is close to one, then your chosen percentage is applied exactly, so every step is a visible change.

### Desktop pranks can be turned on (2026-12-11)

#### Changed
- The icon, cursor and window pranks are now available in Settings, Desktop pranks. The owner made them available without running the on-PC checks in `docs/ICON-SPIKE.md`, so they were tested with fakes only.
- They are still off by default. Each one runs only after you turn it on and confirm the consent window, and only while you are idle, nothing is paused, hidden or locked and no fullscreen app is in front. The panic hotkey, Pause, fullscreen, lock and disconnect still stop and undo a running prank, and **Restore my icons** still replays the undo file.

### Wall climb animation (2026-12-11)

Based on feedback that the cat slid up and down walls in its idle pose. Checked on a rendered preview and by automated tests; not yet seen on screen.

#### Changed
- The default cat (`assets/builtin-pack-v3`) gains a 6-frame `climb` loop: upright against the wall, head up, pads on the wall stepping in diagonal pairs, tail hanging and swaying. The same even loop is used going up and backing down. It is mirrored for left-hand walls like every other pose.
- To stay within the 32-animation pack limit, the second jump variant (`jump_b`, the same leap as `jump_a` with another face) was dropped; jumps always use `jump_a`.

### Feeding and the house (2026-12-11)

Based on feedback that the house did nothing and feeding did not matter. Not seen on screen; covered by automated tests only.

#### Changed
- Food is always answered: when food is put out, the pet runs to the bowl within about a second at any hunger level (a sleeping pet comes out of the house for it). It eats with a new head-down `eat` clip, then looks happy for about 8 seconds with a heart and "Yum!".
- The default cat (`assets/builtin-pack-v3`) gains the `eat` clip; the happy pose uses its `idle_happy` strip. To stay within the 32-animation pack limit, the second run variant (`run_b`) was dropped.
- Clicking the empty house calls the pet in (it runs there and sleeps inside); clicking it again brings it out with a stretch. While it is inside, its sleeping head shows in the doorway with "Zz".
- Spontaneous house naps: about half of the pet's ordinary sleeps happen in the house (if it can reach it) for 30 to 90 seconds, at most once every 10 minutes and never on Calm. These naps end on their own timer, not when energy is full.
- Awake hunger now drops at 30 per hour (was 12), so a fed pet is hungry after about an hour; it then waits by the empty bowl. Napping and offline rates are unchanged.

### New default cat (2026-12-09)

#### Changed
- The built-in pet is now the side-view calico from `assets/builtin-pack-v3` (schema version 2, with mood idles and extra poses), approved by the owner. It is shipped under the same `assets\builtin-pack` folder name next to the program. The previous art stays in the repository at `assets/builtin-pack`. `assets/builtin-pack-v2` is still only a candidate.
- The app icon and tray faces are unchanged.

### Multiple pets (2026-12-06)

#### Added
- A **Pets** section in Settings lets you add pets (up to 3, each with its own name, skin, needs and position) and remove added pets after a confirmation. You still start with one pet; nothing adds a second pet for you. Added pets are saved in `pets.json` in your data folder (local only, never sent anywhere), which is not created while you have one pet.
- Pets share one bowl (one portion, one eater) and one house (one sleeper), and one pet may chase another. Chase is the only pet-to-pet interaction. A fullscreen app hides only the pets on its monitor; the panic hotkey and the hide switch hide all pets.

#### Known limitations
- Not yet seen on screen; covered by automated tests only.
- Idle CPU with several pets was not measured in the real app, so 3 pets is the provisional maximum.
- Added pets cannot ride windows, play with desktop icons or switch back to the built-in pet.

### Chase climbing (2026-12-06)

#### Added
- When the cursor is above the pet and Chase the cursor is on (not Calm), the pet may hop onto a low window top or climb the nearest screen edge toward the cursor height, then drops. It does not climb an edge that a window covers.

#### Changed
- A chase is no longer ended by its own 60 second cooldown, so the chase now lasts up to 8 seconds as documented (this also makes the pounce reachable).

#### Known limitations
- Not yet seen on screen; covered by automated tests only.
- Icons are not climbable. Threshold tuning stays open.

### Living pet feel (2026-12-06)

#### Added
- A return greeting by how long you were idle (5 minutes, 30 minutes, 4 hours), at most once every 10 minutes.
- An idle ladder (yawn, sleepy, nap) and a stretch when the pet wakes.
- The pet faces the cursor when resting, with a dead zone and a rate cap.
- A pounce when a chase reaches the cursor and a short invite to play.
- Optional skin clips are described in docs/SKIN-PACKS.md; a skin without them falls back silently.

#### Known limitations
- Not yet seen on screen; covered by automated tests only.
- Sound and threshold tuning are not included.

### Skin tools (2026-12-03)

#### Added
- A skin author tool in the repository (`tools/DesktopPet.PackTool`), not part of the installer or releases.
- `validate`: checks a pack with the app's own rules and strict PNG decoder and prints every problem with a suggested fix.
- `preview` (also by dragging a folder onto the built exe): writes one offline HTML page with every animation and the action by emotion table.
- `import-shimeji`: makes a new version 2 pack from a local, unzipped Shimeji-format folder, with a loss report. It is experimental, tested on synthetic packs only; compatibility with real packs is unverified. Not affiliated with any Shimeji software. Importing grants no rights to the art.
- Documents: an Author tool section in `docs/SKIN-PACKS.md` and the new `docs/SHIMEJI-IMPORT.md`.

#### Changed
- The pack path rules moved into a shared helper; what the app accepts is unchanged.

#### Known limitations
- Neither the preview page in a browser nor an imported pack in the app has been looked at on screen.
- Only English tag names and UTF-8 or UTF-16 XML are supported; no zip input.

### Playful interaction and reactions (2026-11-07)

#### Added
- Playful dodge: sometimes the pet hops away from a click. Never twice in a row, at most a few per hour with a 5 minute gap, off on Calm activity, never while held or dragged or during full-screen.
- Time of day: a greeting at 06:00 and a late-evening remark at 22:00.
- Battery: a sad look and a bubble at 20 percent or below on battery, once per discharge.
- Open windows: a curious look when three or more new windows open within a few seconds, and also when three or more windows close within a few seconds. Off by default, never a bubble.
- Four switches in a new Settings group: Playful dodge, React to time of day, React to battery, React to open windows.
- One new first-run bullet about the dodge.
- Three new bubble texts: "Good morning!", "It's getting late" and "Low battery, plug in?".
- A Reactions section in PRIVACY.md describing what the reactions read.

#### Not done / Known issues
- Reactions to notifications arriving are not in this version. Windows offers no privacy-safe signal for notifications in an unpackaged app. The pet only stays quiet during quiet time, busy and presentation states.
- Not yet seen on screen; covered by automated tests only.

### Life and expression (2026-11-07)

#### Added
- Emotions: the pet has a mood (neutral, happy, sad, sleepy, excited, grumpy, scared, curious, lonely) that follows what happens to it and nudges how it behaves. The mood shows through pose and animation only; there are no new bubbles or symbols.
- Variants: a skin may offer several weighted looks for an action and pick by mood.
- Grab, throw and landing: anticipation before a jump, landing and hard-landing clips, a hang while held, a thrown pose, a turn clip and small idle fidgets, all optional for a skin.
- Skin format version 2 (`docs/SKIN-PACKS.md`): an optional `variants` map, 64 x 64 frames, limits of 12 variants per action, 64 entries, 384 frames and 24 MiB, and a 12 fps cap on rest-class clips. Version 1 packs load as before; version 3 and later are rejected.
- A byte-capped frame cache so bigger version 2 packs keep memory bounded.
- Settings has one **Expressive animations** checkbox in the Appearance group: on by default, applies at once, and turning it off gives the previous behaviour.
- Candidate pack `assets/builtin-pack-v2`: generated by the in-repo ArtGen tool (replaceable by any pack). It is candidate art, not the default pet and not loaded unless you copy it into a new folder in the user skins folder and select it (steps in `docs/SKIN-PACKS.md`; remove the folder to go back).

#### Not verified
- Not yet seen on screen; whether the moods read well has not been judged by a person. The candidate art has only structural automated tests.

### Desktop icons and pranks (2026-11-06)

#### Added
- Icon play: the pet walks to a desktop icon, hops on, sits 5 to 8 seconds and pretends to push it. It is read-only: it never moves icons, and it degrades quietly when the desktop is hidden or Explorer restarts.
- Opt-in pranks, fully built and tested with fakes: icon moves with a saved undo file and an automatic return after 2 minutes, a cursor grab of up to 2 seconds, and a window nudge of 4 pixels. They shipped off and disabled with the status "Off: not verified on this PC yet" (see docs/ICON-SPIKE.md).
- Restore my icons now replays the saved undo file and shows real messages (nothing to undo, all returned, some returned and some left alone).
- First-enable confirmation window and prank status lines in Settings.
- Panic, Pause, fullscreen on any monitor, lock and disconnect stop and undo pranks; pranks are refused in a remote session.
- Spike tool `tools/IconSpike` and `scripts/spike-icons.ps1`, and `scripts/phase7-smoke.ps1`.
- Developer switch `DESKTOPPET_SHELL=none` (null desktop shell; used by all smokes).

#### Changed
- The prank toggles are real controls. Windows session disconnect now pauses like a lock and reconnect resumes.
- `scripts/verify-03-13-resilience.ps1` accepts three more content-free log prefixes.

#### Fixed
- Fullscreen detection no longer treats click-through overlay windows as fullscreen apps. Some overlays (for example the NVIDIA Overlay) keep a transparent monitor-sized window open all the time; the pet, house and bowl were hidden on that monitor for as long as it ran, and the log said "Fullscreen hide: monitor 0". This is very likely the cause of an earlier "pet went missing while watching a movie" report (not proven to be the only cause). A real fullscreen game, video or slideshow still hides the pet.

#### Known issues
- `scripts/phase5-smoke.ps1` and `scripts/fullscreen-smoke.ps1` can FAIL with "did not hide under the monitor-sized window" when a maximized window is in front: the scripts' helper window is then not on top, so there is no fullscreen app in front and the detector is right to stay visible. Run them with no maximized window in front.
- The test `WindowTrackerTests.RealHook_CreateDispose_AndNoOpAfter` is flaky: it failed once in one full run and passes in isolation and on rerun.

### Settings and full shell (2026-11-05)

#### Added
- Settings window, opened from the tray menu: pet size (100 / 150 / 200%), activity level (Calm / Normal / Chaotic), sound (off by default, with a volume slider), switches for speech bubbles, cursor chasing and Ask before quitting, a skin picker with Refresh and Open skins folder, the panic hotkey with a Change button, Start with Windows, a Show pet button, and Reset to defaults (two steps). Every change applies immediately and is saved with a durable atomic write.
- Skin picker: choose a pack from the skins folder; a pack that fails validation is refused with the first reason shown and the previous skin stays. A saved skin that is no longer valid runs the built-in pet for that session and keeps the saved choice.
- Panic hotkey: default `Ctrl+Alt+Shift+P`. Hides the pet, house, bowl and bubbles on all monitors at once; they stay hidden until tray Show pet or the Settings Show pet button. Changeable in Settings by pressing the new combination (at least two modifiers, no Win key); a combination another program already owns is reported and the previous one is kept. Uses the system hotkey API only, with no keyboard hook.
- Full tray menu: Pause / Resume, Hide pet / Show pet, Feed the pet, Settings..., Restore my icons, Quit, each with a keyboard letter.
- First-run welcome window: shown once, about 1.5 seconds after the pet first appears, with short tips and an Open settings button.
- Prank toggles: the three prank switches are shown, off and disabled with "Not available yet".
- Start with Windows: implemented (per-user Run key, removed on uninstall) but the toggle ships disabled with "Not verified in this build" until it is verified on an installed copy.
- Settings file schema version 2 with an in-memory upgrade from version 1; a file from a newer version is never renamed to `.bad` (it is backed up and defaults load); every value is clamped.
- `scripts\phase6-smoke.ps1` (panic hide and settings robustness end to end).

#### Changed
- Hiding for any reason (panic, tray Hide, fullscreen) now closes an open quit bubble silently as Stay and never opens the old dialog.
- Saves of the settings and state files are durable (written to a temp file, flushed and swapped in).

#### Fixed
- The first-run welcome and the first settings save never happened: the pet drew its first frame before the app subscribed to the "first presented" event, so the first-run timer was never scheduled. Found by `phase6-smoke.ps1` and fixed by checking whether the pet has already presented right after subscribing.

#### Known issues
- A game that reads raw input may bypass the panic hotkey, so the combination may not fire there (accepted risk). The fullscreen gate still hides the pet in such a game.
- Start with Windows stays disabled until it is verified on an installed build.
- Starting a second copy of the app is still silent.

### Behavior, needs and home (2026-11-01)

#### Added
- Needs: hunger, energy and happiness decay over wall-clock time (per hour awake: hunger -12, energy -8, happiness -6; napping is gentler) and steer what the pet does. Time spent closed is capped at 8 hours at half rate with floors of 25, so the pet is never punished and never dies. A "Welcome back" bubble appears after 1 hour or more away.
- Click and hover reactions: clicking pets it (heart, happier); four quick clicks annoy it (shake, "!", runs away briefly, never lowers needs); hovering gives one heart per 30 seconds. Code-drawn emotes (heart, Zzz, "!", hungry) and short speech bubbles, at most one routine bubble per 20 seconds.
- Cursor look and chase: the pet looks at the cursor and sometimes chases it (8 s max, 60 s cooldown, stops short, same monitor only). Polled at 5 Hz only while you are active.
- Away detection: after 3 minutes without input the pet naps, and stretches with a "!" when you return (noticed within about 15 seconds, or at once on a click or hover). Uses a single idle query, with no keyboard or mouse hooks (a test enforces this).
- House and bowl: two movable desktop props. Click the bowl to put food out and the pet walks over and eats; when energy is low it walks to the house and sleeps (click the house to wake it). They sit on floors or window tops, glide to the floor if their window goes away, and keep their positions across restarts.
- Fullscreen: each prop hides only on its own monitor, like the pet.
- Quit confirmation is now a speech bubble from the pet ("Bye!" / "Stay", 8 s timeout means Stay, mouse only). The old dialog is the fallback when the bubble cannot show, and the tray menu still has Quit.
- Save file schema version 2 (needs and prop positions) with a migration that keeps your saved position from version 1; the old file is never renamed to `.bad`.
- `scripts\phase5-smoke.ps1` and dev-only `DESKTOPPET_NEEDS_TIMESCALE` (Debug builds only).

#### Changed
- `PetWindow` now builds on a shared layered-window base (`LayeredSpriteWindow`), also used by props and bubbles.
- The behavior selector offers 12 behaviors instead of 8.

### Window floors and fullscreen safety (2026-11-01)

#### Added
- Window floors: the pet stands on the tops of visible windows. Hidden, minimized, cloaked, shell, other-desktop and maximized windows never become floors; window sides are not walls, so walking off an edge is a fall. Elevated windows can be walked on (read-only).
- Autonomous reach: the pet occasionally hops onto a window top within jump reach.
- Ride and fall: the pet rides a window you drag; when that window closes, minimizes or is covered it falls after a short 150 ms debounce. A Win+D burst holds the pet up for up to 2 s, then it glides to the floor.
- Fullscreen safety: the pet hides on a monitor where a fullscreen app (video, game, slideshow; any graphics API) is in front and returns in place when it exits. A hidden pet costs no wakeups.
- Virtual desktops: the pet follows you to the active virtual desktop, using the documented virtual desktop API only.
- One-shot, debounced re-raise of the pet when a windowed topmost app covers it.
- Window event plumbing: out-of-context WinEvent hooks plus a debounced enumeration (100 ms quiet, 250 ms cap), routed through the existing revalidate path with no new timers. Window titles are never read or logged.
- `scripts\fullscreen-smoke.ps1` and `DESKTOPPET_PROBE=1` window/fullscreen diagnostics.

#### Known issues
- The virtual desktop move path and real games/video (including Vulkan/OpenGL fullscreen) have not been run on real hardware yet.
- A fullscreen window on a different monitor than the pet has only been tested on a single monitor.

### Physics and static world (2026-10-31)

#### Added
- Autonomous behavior: the pet walks, runs, idles, sits, sleeps, jumps and climbs screen edges, chosen by a seeded weighted selector.
- Gravity physics: the pet falls, bounces and lands on the taskbar (any edge, including auto-hide) or the bottom of the work area.
- Screen edges and gaps between monitors act as walls; a pet that ends up off-screen glides back to the nearest valid spot.
- Grab, swing and struggle: a held pet sways with the cursor (window translation, no cropped art) and struggles in bursts.
- Throw: release velocity is estimated from recent cursor movement; the pet flies, bounces, lands or grabs a wall.
- Resilience: the pet revalidates its position after suspend/resume, session lock/unlock, display on/off, display and DPI changes, work-area changes and Explorer restarts, with a clock-gap backstop and a frozen-gravity guard while the taskbar window is missing.
- Auto-hide taskbar handling: falls back to the monitor edge when the work area does not exclude a hidden taskbar.
- `DESKTOPPET_PROBE=1` diagnostics and `scripts\ovl06-smoke.ps1` survival smoke test.
- `DESKTOPPET_REST_ONLY=1` hook and `-RestOnly` switch on `scripts\measure-idle-cpu.ps1`.
- Follow-up to the "pet went missing while watching a movie" report (2026-11-01):
  - Crash and failure logging: unhandled UI-thread, AppDomain and unobserved-task exceptions are logged; per-tick and mouse-handler failures are caught and logged, and the app shuts down cleanly only after 20 failures in 30 s.
  - The display-off pause now logs every pause enter/exit and self-heals a lost "display on" event: it also clears on unlock, resume, display/DPI/taskbar events, a click on the pet, or a 4 hour safety ceiling.
  - Lifecycle logging (start with process id, exit code, pause reasons). Window titles are never logged.
  - Tests no longer write to your real `%APPDATA%\DesktopPet` log.
  - `scripts\verify-03-13-resilience.ps1` checks all of the above end to end.

#### Changed
- The controller now runs on a fixed-step simulation (`PetSimulation`, `PetAgent`) instead of the earlier idle stroll.
- Animation lookup falls back to idle for animations the active pack does not declare (documented in `docs\SKIN-PACKS.md`).

#### Removed
- `IdleStroll` and its tests.

### Skins and animation (2026-10-30 to 2026-10-31)

#### Added
- Data-only skin packs: PNG sprite strips plus `pack.json`, with a JSON schema (`schema\pack.schema.json`) and an author guide (`docs\SKIN-PACKS.md`).
- Built-in pack and an example pack (`examples\example-pack`).
- Pack validator rejecting bad JSON, missing frames, path traversal, symlinks and oversized images; the app falls back to the built-in pet and shows one tray notification.
- `DESKTOPPET_PACK_DIR` to try a custom pack.
- Tray balloon notifications and a local log file under `%APPDATA%\DesktopPet\logs`.
- Pack-keyed frame cache and strip loader.

### Overlay foundation (2026-10-30)

#### Added
- Transparent, always-on-top, non-activating pet window that clicks through on transparent pixels, with no taskbar or Alt-Tab entry.
- Per-monitor DPI rendering with seam hysteresis, including negative-coordinate monitors (verified on one monitor, two-monitor checks pending hardware).
- Idle loop that sleeps between frame changes: 0.013-0.020% CPU idle.
- Drag with a 4 px threshold, 180 ms glide after bad drops, and position persistence (`state.json`, `settings.json` in `%APPDATA%\DesktopPet`, atomic saves, `.bad` recovery).
- Single-instance enforcement.
- Raw `Shell_NotifyIcon` tray with Pause/Resume and Quit, a dimmed paused icon, and a single non-modal Quit confirmation (Enter = Quit, Esc = Cancel).
- Debug-only diagnostics overlay.
- Velopack installer (`scripts\pack.ps1`), unsigned, no UAC prompt.

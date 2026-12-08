# Changelog

All notable changes to Desktop Pet are recorded here. Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). There is no tagged release yet, so everything is under *Unreleased*, grouped by development phase (newest first).

## [0.1.0] - unreleased until the owner publishes

The first public version (planned). Release pipeline files are written but have not been run, and nothing here has been signed, uploaded or published yet. A clean-machine install and uninstall and the on-screen checks are unverified.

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

## [Unreleased]

### Phase 11: Multiple Pets (2026-12-06)

Not released: there is no Phase 11 release and the release stays blocked. Nothing was published, pushed or uploaded.

#### Added
- MULTI-01: a **Pets** section in Settings lets you add pets (up to 3, each with its own name, skin, needs and position) and remove added pets after a confirmation. You still start with one pet; nothing adds a second pet for you. Added pets are saved in `pets.json` in your data folder (local only, never sent anywhere), which is not created while you have one pet.
- MULTI-02: pets share one bowl (one portion, one eater) and one house (one sleeper), and one pet may chase another. Chase is the only pet-to-pet interaction. A fullscreen app hides only the pets on its monitor; the panic hotkey and the hide switch hide all pets.

#### Known limitations
- Nothing from this phase has been seen on screen. The manual checks MC-159 to MC-164 were skipped because the owner declined manual checks; the phase is verified by automated tests only.
- The multi-pet CPU spike was not run (the PC was not in a state that accepts it), so 3 pets is the provisional maximum and idle CPU at that maximum was not measured in the real app.
- Added pets cannot ride windows, play with desktop icons or switch back to the built-in pet.

### Phase 15: Chase Climbing (2026-12-06)

Not released: there is no Phase 15 release and the release stays blocked. Nothing was published, pushed or uploaded.

#### Added
- FEEL-05: when the cursor is above the pet and Chase the cursor is on (not Calm), the pet may hop onto a low window top or climb the nearest screen edge toward the cursor height, then drops. It does not climb an edge that a window covers.

#### Changed
- A chase is no longer ended by its own 60 second cooldown, so the chase now lasts up to 8 seconds as documented (this also makes the Phase 14 pounce reachable). Flagged for the owner.

#### Known limitations
- Nothing from this phase has been seen on screen. The manual checks MC-155 to MC-158 were skipped because the owner declined manual checks.
- Icons are not climbable. Climb art for a fuller look and threshold tuning stay open.

### Phase 14: Living Pet Feel (2026-12-06)

Not released: there is no Phase 14 release and the release stays blocked. Nothing was published, pushed or uploaded.

#### Added
- FEEL-01: a return greeting by how long you were idle (5 minutes, 30 minutes, 4 hours), at most once every 10 minutes.
- FEEL-02: an idle ladder (yawn, sleepy, nap) and a stretch when the pet wakes.
- FEEL-03: the pet faces the cursor when resting, with a dead zone and a rate cap.
- FEEL-04: a pounce when a chase reaches the cursor and a short invite to play.
- Optional skin clips are described in docs/SKIN-PACKS.md; a skin without them falls back silently.

#### Known limitations
- Nothing from this phase has been seen on screen. The manual checks MC-149 to MC-154 were skipped because the owner declined manual checks.
- Chase climbing, new art, sound and threshold tuning are not part of this phase.

### Phase 12: Skin Tools (2026-12-03)

Not released: there is no Phase 12 release and the release stays blocked. Nothing was published, pushed or uploaded.

#### Added
- A skin author tool in the repository (`tools/DesktopPet.PackTool`), not part of the installer or releases.
- `validate`: checks a pack with the app's own rules and strict PNG decoder and prints every problem with a suggested fix.
- `preview` (also by dragging a folder onto the built exe): writes one offline HTML page with every animation and the action by emotion table.
- `import-shimeji`: makes a new version 2 pack from a local, unzipped Shimeji-format folder, with a loss report. It is experimental, tested on synthetic packs only; compatibility with real packs is unverified. Not affiliated with any Shimeji software. Importing grants no rights to the art.
- Documents: an Author tool section in `docs/SKIN-PACKS.md` and the new `docs/SHIMEJI-IMPORT.md`.

#### Changed
- The pack path rules moved into a shared helper; what the app accepts is unchanged.

#### Known limitations
- Nothing from this phase has been looked at on screen: neither the preview page in a browser nor an imported pack in the app.
- Only English tag names and UTF-8 or UTF-16 XML are supported; no zip input.

### Phase 10: Playful Interaction & Reactions (2026-11-07)

Not released: there is no Phase 10 release and the release stays blocked. This phase was done as code-only work under the owner's 2026-11-07 waiver. Nothing was published, pushed or uploaded.

#### Added
- Playful dodge: sometimes the pet hops away from a click. Never twice in a row, at most a few per hour with a 5 minute gap, off on Calm activity, never while held or dragged or during full-screen.
- Time of day: a greeting at 06:00 and a late-evening remark at 22:00.
- Battery: a sad look and a bubble at 20 percent or below on battery, once per discharge.
- Open windows: a curious look when three or more new windows open within a few seconds, and also when three or more windows close within a few seconds. Off by default, never a bubble. PRIVACY.md (line 32) names only opened windows, so the count of closed windows is not yet covered by the draft privacy wording and awaits the owner sign-off (OO-10-1).
- Four switches in a new Settings group: Playful dodge, React to time of day, React to battery, React to open windows.
- One new first-run bullet about the dodge.
- Three new bubble texts: "Good morning!", "It's getting late" and "Low battery, plug in?".
- A DRAFT section in PRIVACY.md describing what the reactions read. The wording is pending owner approval (OO-10-1) and is not published.

#### Changed
- Nothing existing.

#### Not done / Known issues
- Reactions to notifications arriving are not in this version (the notification-arrival reaction is cut). Windows offers no privacy-safe signal for notifications in an unpackaged app. The pet only stays quiet during quiet time, busy and presentation states. REACT-01 is delivered with the deferral pending owner acknowledgement (OO-10-2, non-blocking).
- The manual checks MC-136 to MC-143 were skipped by the owner (not run). Nothing in this phase has been run or checked on screen; it is covered by automated tests only.
- Not released: release is blocked, and the Phase 9 smoke re-run is still pending. The PRIVACY wording sign-off OO-10-1 is open.

### Phase 9: Life & Expression (2026-11-07)

Not released: there is no Phase 9 release. Status: candidate, not the default; art provenance/licence OO-1 and swap OO-2 still pending. The owner has not yet confirmed the licence and provenance of the generated art (OO-1) and has not approved making the new pack the default pet (OO-2). Executing this phase also depended on the Phase 8 gates passing or on a written waiver from the owner (not waived); no Phase 9 release will exist until the Phase 8 owner items (signing, licence, repository address, pinned hashes) are done.

#### Added
- Emotions: the pet has a mood (neutral, happy, sad, sleepy, excited, grumpy, scared, curious, lonely) that follows what happens to it and nudges how it behaves. The mood shows through pose and animation only; there are no new bubbles or symbols.
- Variants: a skin may offer several weighted looks for an action and pick by mood.
- Grab, throw and landing: anticipation before a jump, landing and hard-landing clips, a hang while held, a thrown pose, a turn clip and small idle fidgets, all optional for a skin.
- Skin format version 2 (`docs/SKIN-PACKS.md`): an optional `variants` map, 64 x 64 frames, limits of 12 variants per action, 64 entries, 384 frames and 24 MiB, and a 12 fps cap on rest-class clips. Version 1 packs load as before; version 3 and later are rejected.
- A byte-capped frame cache so bigger version 2 packs keep memory bounded.
- Settings has one **Expressive animations** checkbox in the Appearance group: on by default, applies at once, and turning it off gives the previous behaviour.
- Candidate pack `assets/builtin-pack-v2`: generated by the in-repo ArtGen tool (replaceable by any pack). It is candidate art, not the default pet and not loaded unless you copy it into a new folder in the user skins folder and select it (steps in `docs/SKIN-PACKS.md`; remove the folder to go back). Expressive visuals appear only when this candidate or another version 2 pack is loaded; the shipped built-in pet has no new art. With the setting on, it still changes how the shipped pet behaves (mood nudges how often it walks, runs, jumps or sits; a short 0.12 s pause before a wander jump; a different pose on hard landings only when the pack has one). None of this has been checked on screen. With the setting off, behaviour matches the previous version (checked by automated tests only).

#### Not run / not verified
- Nothing in this phase has been checked on screen by the owner. The owner declined the manual checks, so MC-131 to MC-135 are marked SKIP (not run).
- The candidate art has only structural automated tests; whether the moods read well has not been judged by a person.
- A long run (60 minutes) with a visible pet and expressive animations is not recorded here unless a measurement is listed elsewhere; do not read this entry as a performance claim.

### Phase 7: Desktop Icons & Pranks (2026-11-06)

Implemented and passing the automated tests (1965 tests: 1961 passed, 4 skipped opt-in live-read tests) and most of the scripted gates recorded in `.planning/phases/07-desktop-icons-pranks/07-20-SUMMARY.md`. Nothing in this phase has been checked on screen by the owner: the owner declined the manual checks (MC-93 to MC-118 are marked SKIP). The Windows 11 verification spike (`tools/IconSpike`, `docs/ICON-SPIKE.md`) was authored but was not run, so the three prank verified flags are still false and every prank is switched off.

#### Added
- Icon play (ICON-01, ICON-02): the pet walks to a desktop icon, hops on, sits 5 to 8 seconds and pretends to push it. It is read-only: it never moves icons, and it degrades quietly when the desktop is hidden or Explorer restarts.
- Opt-in pranks, fully built and tested with fakes (PRANK-02 to PRANK-06): icon moves with a saved undo file and an automatic return after 2 minutes, a cursor grab of up to 2 seconds, and a window nudge of 4 pixels. They ship OFF and disabled with the status "Off: not verified on this PC yet" until a human verifies them (see docs/ICON-SPIKE.md).
- Restore my icons now replays the saved undo file and shows real messages (nothing to undo, all returned, some returned and some left alone).
- First-enable confirmation window and prank status lines in Settings.
- Panic, Pause, fullscreen on any monitor, lock and disconnect stop and undo pranks; pranks are refused in a remote session.
- Spike tool `tools/IconSpike` and `scripts/spike-icons.ps1` (authored, not run), and `scripts/phase7-smoke.ps1`.
- Developer switch `DESKTOPPET_SHELL=none` (null desktop shell; used by all smokes).

#### Changed
- The prank toggles are real controls (still disabled while unverified). Windows session disconnect now pauses like a lock and reconnect resumes.
- `scripts/verify-03-13-resilience.ps1` accepts three more content-free log prefixes.

#### Fixed
- Fullscreen detection no longer treats click-through overlay windows as fullscreen apps. On the owner's PC the NVIDIA Overlay keeps a transparent monitor-sized window open all the time; the pet, house and bowl were hidden on that monitor for as long as it ran, and the log said "Fullscreen hide: monitor 0". This is very likely the cause of the earlier "pet went missing while watching a movie" report (not proven to be the only cause). A real fullscreen game, video or slideshow still hides the pet. Confirmed with the real overlay present: no hide lines in an 8-second run. (Fix `04-16`, `.planning/phases/04-window-floors-fullscreen-safety/04-16-FULLSCREEN-OVERLAY-FIX.md`.)

#### Known issues
- `scripts/phase5-smoke.ps1` and `scripts/fullscreen-smoke.ps1` currently FAIL on this PC with "did not hide under the monitor-sized window". Cause (found by the overlay fix): the scripts' helper window is not on top of a maximized browser window, so there is no fullscreen app in front and the detector is right to stay visible. They passed in earlier sessions when nothing was maximized. They need to be re-run with no maximized window in front (or the helper made reliably topmost); this was not fixed and no threshold was weakened.
- The Phase 4 test `WindowTrackerTests.RealHook_CreateDispose_AndNoOpAfter` is flaky: it failed once in one full run and passes in isolation and on rerun.

### Phase 6: Settings & Full Shell (2026-11-05)

Implemented and passing automated tests (1202 tests, plus the scripted end-to-end gates recorded in `.planning/phases/06-settings-full-shell/06-24-SUMMARY.md`). Nothing in this phase has been checked on screen by the owner: the owner declined the manual checks (MC-38 to MC-92 are marked SKIP), so on-screen behaviour is covered by automated tests and smoke scripts only.

#### Added
- Settings window, opened from the tray menu: pet size (100 / 150 / 200%), activity level (Calm / Normal / Chaotic), sound (off by default, with a volume slider), switches for speech bubbles, cursor chasing and Ask before quitting, a skin picker with Refresh and Open skins folder, the panic hotkey with a Change button, Start with Windows, a Show pet button, and Reset to defaults (two steps). Every change applies immediately and is saved with a durable atomic write.
- Skin picker (SKIN-03): choose a pack from the skins folder; a pack that fails validation is refused with the first reason shown and the previous skin stays. A saved skin that is no longer valid runs the built-in pet for that session and keeps the saved choice.
- Panic hotkey (SHELL-02): default `Ctrl+Alt+Shift+P`. Hides the pet, house, bowl and bubbles on all monitors at once; they stay hidden until tray Show pet or the Settings Show pet button. Changeable in Settings by pressing the new combination (at least two modifiers, no Win key); a combination another program already owns is reported and the previous one is kept. Uses the system hotkey API only, with no keyboard hook.
- Full tray menu (SHELL-01): Pause / Resume, Hide pet / Show pet, Feed the pet, Settings..., Restore my icons, Quit, each with a keyboard letter.
- First-run welcome window (SHELL-06): shown once, about 1.5 seconds after the pet first appears, with short tips and an Open settings button.
- Prank toggles (PRANK-01): the three prank switches are shown, off and disabled with "Not available yet". A prank gate refuses every prank in this phase.
- Start with Windows (SHELL-04): implemented (per-user Run key, removed on uninstall) but the toggle ships disabled with "Not verified in this build" until the Velopack layout spike (`06-SPIKE.md`, both verdicts INCONCLUSIVE) is run on a normal shell.
- Settings file schema version 2 with an in-memory upgrade from version 1; a file from a newer version is never renamed to `.bad` (it is backed up and defaults load); every value is clamped and prank flags are always forced off.
- `scripts\phase6-smoke.ps1` (panic hide and settings robustness end to end).

#### Changed
- Hiding for any reason (panic, tray Hide, fullscreen) now closes an open quit bubble silently as Stay and never opens the old dialog.
- Saves of the settings and state files are durable (written to a temp file, flushed and swapped in).

#### Fixed
- The first-run welcome and the first settings save never happened: the pet drew its first frame before the app subscribed to the "first presented" event, so the first-run timer was never scheduled. Found by `phase6-smoke.ps1` on its first real run (unit tests did not catch it) and fixed by checking whether the pet has already presented right after subscribing.

#### Known issues
- A game that reads raw input may bypass the panic hotkey, so the combination may not fire there (accepted risk). The fullscreen gate still hides the pet in such a game.
- Start with Windows stays disabled until it is verified on an installed build.
- Starting a second copy of the app is still silent.
- Owner sign-off for Phases 3 to 6 was declined; MC-38 to MC-92 are SKIP and no on-screen behaviour of this phase has been verified by a person.
- Prank toggles are placeholders; pranks arrive in a later phase.

### Phase 5: Behavior, Needs & Home (2026-11-01)

Implemented and passing automated tests (about 914 tests; idle CPU 0.013% at rest). The on-screen checks MC-53 to MC-69 in `manual-check.md` are deferred until after Phase 6. This phase completes OVL-04 (the house and bowl hide on fullscreen like the pet).

#### Added
- Needs (HOME-02, HOME-05): hunger, energy and happiness decay over wall-clock time (per hour awake: hunger -12, energy -8, happiness -6; napping is gentler) and steer what the pet does. Time spent closed is capped at 8 hours at half rate with floors of 25, so the pet is never punished and never dies. A "Welcome back" bubble appears after 1 hour or more away.
- Click and hover reactions (INT-03, SKIN-05): clicking pets it (heart, happier); four quick clicks annoy it (shake, "!", runs away briefly, never lowers needs); hovering gives one heart per 30 seconds. Code-drawn emotes (heart, Zzz, "!", hungry) and short speech bubbles, at most one routine bubble per 20 seconds.
- Cursor look and chase (INT-04): the pet looks at the cursor and sometimes chases it (8 s max, 60 s cooldown, stops short, same monitor only). Polled at 5 Hz only while you are active.
- Away detection (INT-05): after 3 minutes without input the pet naps, and stretches with a "!" when you return (noticed within about 15 seconds, or at once on a click or hover). Uses a single idle query, with no keyboard or mouse hooks (a test enforces this).
- House and bowl (HOME-01, HOME-03, HOME-04): two movable desktop props. Click the bowl to put food out and the pet walks over and eats; when energy is low it walks to the house and sleeps (click the house to wake it). They sit on floors or window tops, glide to the floor if their window goes away, and keep their positions across restarts.
- Fullscreen (OVL-04): each prop hides only on its own monitor, like the pet.
- Quit confirmation is now a speech bubble from the pet ("Bye!" / "Stay", 8 s timeout means Stay, mouse only). The old dialog is the fallback when the bubble cannot show, and the tray menu still has Quit.
- Save file schema version 2 (needs and prop positions) with a migration that keeps your saved position from version 1; the old file is never renamed to `.bad`.
- `scripts\phase5-smoke.ps1`, dev-only `DESKTOPPET_NEEDS_TIMESCALE` (Debug builds only) and manual checks MC-53 to MC-69.

#### Changed
- `PetWindow` now builds on a shared layered-window base (`LayeredSpriteWindow`), also used by props and bubbles.
- The behavior selector offers 12 behaviors instead of 8.

#### Known issues
- Sit, sleep, jump, climb, eat and annoyed use placeholder idle-based art or code-drawn glyphs (placeholder art is a locked v1 decision).
- Bubbles and the chase toggle will get on/off switches in the Phase 6 settings window.

### Phase 4: Window Floors & Fullscreen Safety (2026-11-01)

Implemented and passing automated tests (666 tests; idle CPU 0.015% at rest, 0.039% while hidden under fullscreen). The on-screen checks MC-45 to MC-52 in `manual-check.md` are awaiting owner sign-off. OVL-04 stays open until Phase 5 hides the house and bowl with the same gate.

#### Added
- Window floors (MOVE-03): the pet stands on the tops of visible windows. Hidden, minimized, cloaked, shell, other-desktop and maximized windows never become floors; window sides are not walls, so walking off an edge is a fall. Elevated windows can be walked on (read-only).
- Autonomous reach: the pet occasionally hops onto a window top within jump reach.
- Ride and fall (MOVE-04): the pet rides a window you drag; when that window closes, minimizes or is covered it falls after a short 150 ms debounce. A Win+D burst holds the pet up for up to 2 s, then it glides to the floor.
- Fullscreen safety (OVL-04, pet part): the pet hides on a monitor where a fullscreen app (video, game, slideshow; any graphics API) is in front and returns in place when it exits. A hidden pet costs no wakeups.
- Virtual desktops: the pet follows you to the active virtual desktop, using the documented virtual desktop API only.
- One-shot, debounced re-raise of the pet when a windowed topmost app covers it.
- Window event plumbing: out-of-context WinEvent hooks plus a debounced enumeration (100 ms quiet, 250 ms cap), routed through the existing revalidate path with no new timers. Window titles are never read or logged.
- `scripts\fullscreen-smoke.ps1` and `DESKTOPPET_PROBE=1` window/fullscreen diagnostics.
- Manual checks MC-45 to MC-52.

#### Known issues
- The virtual desktop move path and real games/video (including Vulkan/OpenGL fullscreen) have not been run on real hardware yet.
- A fullscreen window on a different monitor than the pet has only been tested on a single monitor.

### Phase 3: Physics & Static World (2026-10-31)

Implemented and passing automated tests (430 tests, idle CPU 0.013% with the pet at rest). The on-screen checks MC-38 to MC-44 in `manual-check.md` are still awaiting owner sign-off.

#### Added
- Autonomous behavior: the pet walks, runs, idles, sits, sleeps, jumps and climbs screen edges, chosen by a seeded weighted selector (MOVE-01).
- Gravity physics: the pet falls, bounces and lands on the taskbar (any edge, including auto-hide) or the bottom of the work area (MOVE-02).
- Screen edges and gaps between monitors act as walls; a pet that ends up off-screen glides back to the nearest valid spot (MOVE-05).
- Grab, swing and struggle: a held pet sways with the cursor (window translation, no cropped art) and struggles in bursts (INT-01).
- Throw: release velocity is estimated from recent cursor movement; the pet flies, bounces, lands or grabs a wall (INT-02).
- Resilience (OVL-06): the pet revalidates its position after suspend/resume, session lock/unlock, display on/off, display and DPI changes, work-area changes and Explorer restarts, with a clock-gap backstop and a frozen-gravity guard while the taskbar window is missing.
- Auto-hide taskbar handling: falls back to the monitor edge when the work area does not exclude a hidden taskbar.
- `DESKTOPPET_PROBE=1` diagnostics and `scripts\ovl06-smoke.ps1` survival smoke test.
- `DESKTOPPET_REST_ONLY=1` hook and `-RestOnly` switch on `scripts\measure-idle-cpu.ps1`.
- Manual checks MC-38 to MC-44.
- Gap closure after the "pet went missing while watching a movie" report (2026-11-01, plans 03-12 and 03-13):
  - Crash and failure logging: unhandled UI-thread, AppDomain and unobserved-task exceptions are logged; per-tick and mouse-handler failures are caught and logged, and the app shuts down cleanly only after 20 failures in 30 s.
  - Display-off pause (D-28 kept) now logs every pause enter/exit and self-heals a lost "display on" event: it also clears on unlock, resume, display/DPI/taskbar events, a click on the pet, or a 4 hour safety ceiling.
  - Lifecycle logging (start with process id, exit code, pause reasons). Window titles are never logged.
  - Tests no longer write to your real `%APPDATA%\DesktopPet` log.
  - `scripts\verify-03-13-resilience.ps1` checks all of the above end to end (10 steps, all PASS).
  - Manual check MC-44b (display-off on real hardware).

#### Changed
- The controller now runs on a fixed-step simulation (`PetSimulation`, `PetAgent`) instead of the Phase 2 idle stroll.
- Animation lookup falls back to idle for animations the active pack does not declare (documented in `docs\SKIN-PACKS.md`).

#### Removed
- `IdleStroll` and its tests.

#### Known issues
- Built-in art has only idle, walk and held strips, so sit, sleep, jump and climb reuse idle frames (sleep shows an eyes-open frame).
- The primary taskbar's auto-hide edge is applied to every monitor.
- Pet stays on the virtual desktop where it was launched, so it can look "missing" after a desktop switch (fix planned in Phase 4).
- The exact cause of the movie disappearance is still unconfirmed (likely a different virtual desktop or a covering fullscreen app). Crash logging now exists, so a recurrence will leave a trace.

### Phase 2: Skins & Animation (2026-10-30 to 2026-10-31)

#### Added
- Data-only skin packs: PNG sprite strips plus `pack.json`, with a JSON schema (`schema\pack.schema.json`) and an author guide (`docs\SKIN-PACKS.md`) (SKIN-01).
- Built-in pack and an example pack (`examples\example-pack`) (SKIN-02).
- Pack validator rejecting bad JSON, missing frames, path traversal, symlinks and oversized images; the app falls back to the built-in pet and shows one tray notification (SKIN-04).
- `DESKTOPPET_PACK_DIR` to try a custom pack.
- Tray balloon notifications and a local log file under `%APPDATA%\DesktopPet\logs`.
- Pack-keyed frame cache and strip loader.

### Phase 1: Overlay Foundation (2026-10-30)

#### Added
- Transparent, always-on-top, non-activating pet window that clicks through on transparent pixels, with no taskbar or Alt-Tab entry (OVL-01, OVL-02).
- Per-monitor DPI rendering with seam hysteresis, including negative-coordinate monitors (OVL-03; verified on one monitor, two-monitor checks pending hardware).
- Idle loop that sleeps between frame changes: 0.013-0.020% CPU idle (OVL-05).
- Drag with a 4 px threshold, 180 ms glide after bad drops, and position persistence (`state.json`, `settings.json` in `%APPDATA%\DesktopPet`, atomic saves, `.bad` recovery).
- Single-instance enforcement.
- Raw `Shell_NotifyIcon` tray with Pause/Resume and Quit, a dimmed paused icon, and a single non-modal Quit confirmation (Enter = Quit, Esc = Cancel).
- Debug-only diagnostics overlay.
- Velopack installer (`scripts\pack.ps1`), unsigned, no UAC prompt.

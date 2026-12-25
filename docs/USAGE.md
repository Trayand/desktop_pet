# Desktop Pet: How to Use

Desktop Pet puts a small animated cat on your Windows desktop. It wanders, falls, lands on the taskbar, and can be picked up and thrown. Right-click a pet to see its name for a few seconds. It never takes keyboard focus, never appears in the taskbar or Alt-Tab, and clicks on transparent pixels go to whatever is underneath.

> **Status:** early development build (no tagged release yet). Items marked *unverified* are implemented and tested by the automated suite but still waiting for an on-screen check by a person.

## Requirements

- Windows 10 (build 17763) or later, 64-bit.
- To build from source: the .NET SDK pinned in `global.json` (.NET 10).

## Starting and stopping

**From source**

```
dotnet build DesktopPet.sln
src\DesktopPet.App\bin\Debug\net10.0-windows10.0.17763.0\DesktopPet.exe
```

**Installer:** download `DesktopPet-win-Setup.exe` from the Releases page and run it (SmartScreen may warn: choose More info, then Run anyway). No admin prompt. To build an unsigned one yourself, run `scripts\pack.ps1`, then `artifacts\releases\DesktopPet-win-Setup.exe`. See "Updates and uninstall" below for what uninstall removes.

Only one copy runs at a time. Starting a second copy does nothing.

The app does not start with Windows unless you turn that on (see "Start with Windows" below). Otherwise launch it yourself after each sign-in.

## First run

The first time you start the app, a small welcome window appears about a second and a half after the pet shows up. It has a few tips (click, drag, feed, the tray icon, quitting, the panic hotkey) and two buttons: **Got it** and **Open settings**. It is shown once and never again. These checks are covered by automated tests and a smoke script but have not been seen on screen by the owner.

The welcome window also has a seventh tip: "Sometimes I'll dodge a click for fun. Turn that off in Settings."

Below the tips is a checkbox, **Let your pets make little sounds**, unticked unless sounds are already on. Ticking it switches sounds on at once and plays a preview; unticking switches them off (see [Sounds](#sounds)).

## The tray icon

Left-click, right-click or double-click the tray icon (it may be in the overflow flyout) to open the menu. The underlined letter in each item is its keyboard shortcut while the menu is open:

| Item (key) | What it does |
|------------|--------------|
| **Pause (P) / Resume (R)** | Freezes the pet in place with zero background wakeups. The tray icon dims while paused. |
| **Hide pet (H) / Show pet (W)** | Hides the pet, house, bowl and bubbles on all monitors, or brings them back. |
| **Feed the pet (F)** | Puts food in the bowl. Greyed out while the bowl already has food. |
| **Throw a ball (B)** | A ball appears next to a pet and pops into the air for a game of fetch. See "Toys" below. |
| **Laser pointer (L)** | Turns a small red laser dot on or off (checked while on). It turns itself off after 60 seconds. |
| **Give a treat (T)** | Drops a treat from the top of the screen to a pet. At most 3 an hour; after that the item is greyed out as "Give a treat (full for now)". |
| **Put toys away (A)** | Removes the ball, the laser dot and any falling treat. |
| **Settings... (S)** | Opens the settings window. |
| **Restore my icons (I)** | Puts back any icons the pet moved and reports real counts: "No icon moves to undo.", how many icons were returned, or how many were returned and how many were left alone because you moved them yourself. Unless you turned the icon prank on, you will normally see the "nothing to undo" message. |
| **Quit (Q)** | Asks for confirmation with a speech bubble from the pet (Bye! / Stay), or the regular dialog (Enter = Quit, Esc = Cancel) if the pet cannot show the bubble. Then saves the pet and your needs and exits. |
| Debug overlay (D) | Debug builds only. Shows a diagnostics overlay. |

## Settings

Open **Settings...** from the tray menu. Every change applies immediately and is saved; there is no OK button. The window has seven tabs so nothing needs scrolling: **Pets** (skin and your pets), **Look** (size, where the pet walks, house and bowl), **Behavior** (activity, speech bubbles, chase the cursor, expressive animations), **Reactions** (playful dodge, time of day, battery, open windows), **Sound**, **Pranks** (with the panic hotkey) and **General** (ask before quitting, start with Windows, updates, logs, reset). The table below lists the controls by topic.

| Tab | Section | Controls |
|-----|---------|----------|
| General | General | Ask before quitting (on or off). |
| Look | Appearance | **Pet size** slider from 50% to 150% in steps of 10 (default 100%; the label shows the current value, and the new size applies when you let go of the slider or use the arrow keys; at 100% the pet is 64 pixels at normal display scaling, 32 pixels at 50%; a size saved as 200% by an older version becomes 150%); **Where your pet walks**: Taskbar and windows (default) or Whole desktop, applies at once to every pet (see "Where your pet walks"). |
| Look | Appearance | **Show the house** (hide or show the house; see "House, bowl and needs"). |
| Look | Appearance | **Balloon house** (off by default): the house floats around on balloons; pets pop it and the balloons grow back. |
| Look | Appearance | **Show the food bowl** (a hidden bowl still appears while there is food in it). |
| Behavior | Behavior | Activity Calm, Normal or Chaotic (how often the pet moves and changes what it does); **Speech bubbles** and **Chase the cursor** (each on or off); **Expressive animations** (on by default, applies immediately; turn it off to get the previous behaviour). Expressive visuals (moods, variants, grab, throw and landing poses) only show when a version 2 skin is loaded, such as the candidate pack described below; the shipped built-in pet looks the same with the checkbox on or off. |
| Behavior | Behavior, under Expressive animations | **React to how you work** (on by default; greyed out while Expressive animations is off). The pets peek at the window you use, get excited when you are busy, doze while you read and remind you to take a break. See "React to how you work". |
| Behavior | Behavior, under Expressive animations | **Pets play together** (on by default; greyed out while Expressive animations is off; does nothing with one pet). With two or more pets out they play tag, play-fight, groom each other, nap side by side and share the bowl; on Calm only the gentle ones. See "Pets play together". |
| Reactions | Playful | **Playful dodge** (on by default), **React to time of day** (on by default), **React to battery** (on by default), **React to open windows** (off by default). Each applies immediately. See "Playful dodge and reactions". |
| Sound | Sound | **Play sounds** (off by default) and a **Volume** slider (0 to 100, default 50). The one switch and the slider control every pet sound, voices included; there are no per-sound switches. Volume 0 is silent. See "Sounds". |
| Pranks | Desktop pranks | Icon pranks, Cursor pranks, Window pranks. Off by default. Turning one on the first time asks for your confirmation; a status line under each switch says whether it can run right now and, if not, why. See Icon play and desktop pranks. |
| Pets | Skin | The pet picker: **Cat (built-in)**, **Hamster (built-in)**, **Dog (built-in)**, **Gecko (built-in)**, **Goose (built-in)**, **Pig, Elephant, Turtle, Duck, Rabbit, Frog, Penguin, Owl, Fox, Red panda, Panda, Monkey, Capybara, Hedgehog, Sheep, Otter, Axolotl, Baby dragon** and **Snake (built-in)**, then your own skins, each with a small picture beside its name; Refresh and Open skins folder (see Choosing a pet type and Custom skins). |
| Pets | Pets | **Add pet**, up to 5 pets (see "Multiple pets"). |
| Pranks | Panic hotkey | Shows the current combination and a Change button. |
| General | Startup | Start with Windows (may be greyed out, see below). |
| General | Updates | Check for updates automatically, a status line and Check now. |
| General | Logs | Open logs folder. |
| Pets | Pet | A Show pet button that brings the pet back after a panic hide. |

**Reset to defaults** works in two steps: the first click asks, the second click (within a few seconds) resets. If you edit `settings.json` by hand while the app is running, the edit is applied at the next launch, not live.

## Panic hotkey

The default combination is **Ctrl+Alt+Shift+P**. Press it anywhere and the pet, house, bowl and bubbles vanish at once on every monitor. They stay hidden until you choose **Show pet** in the tray menu or press **Show pet** in Settings. A panic hide is not remembered across restarts: starting the app again shows the pet.

To change it, open Settings, Pranks, press **Change...** and press the new combination (at least two of Ctrl, Alt and Shift; the Windows key is not allowed; Esc cancels). If another program already uses that combination, the app says so and keeps the previous one.

Note for some keyboard layouts: AltGr is treated by Windows as Ctrl+Alt, so a combination using Ctrl+Alt can type a character instead. If that happens, choose another combination. Some games read raw input and may bypass the hotkey; in a fullscreen game the pet is hidden anyway.

## Start with Windows

The Start with Windows switch is off by default. When it is on, a per-user entry starts the installed app (`current\DesktopPet.exe` inside the install folder) after you sign in, and it keeps working after updates. Uninstalling removes the entry, including the Task Manager startup record.

The switch is only available in an installed copy; it stays **disabled** when you run from a build folder or the portable zip. The installed layout was checked with a scratch test, but a real sign-in launch has not been tried yet, so if the app does not start after sign-in, launch it yourself and please report it.

## Updates and uninstall

When a new version has been downloaded, the tray menu shows **Restart to update**: it quits, installs and starts Desktop Pet again. If you do not pick it, the update installs the next time you quit.

**Check for updates automatically** (Settings, General, Updates) is on by default. About two minutes after the pet first appears, and then every few hours, the app looks at the release page on GitHub. A new version is downloaded quietly and installed when you quit the app; it does not restart the app by itself. GitHub sees the requesting IP address and nothing else is sent (see `PRIVACY.md`). Switch the box off and no checks are made.

The line under the switch tells you what happened, for example "You are up to date", "Version 0.2.0 is ready and installs when you quit", "Last check failed (offline)" or "Update failed verification; still on v0.1.0". Failures never open a pop-up. In a copy that was not installed (for example run from source) it says "Updates work in the installed version", and a build with no release page set says "Updates are not configured in this build".

**Check now** runs a check immediately. It is greyed out when automatic updates are off, when updates are not configured, or when a check is already running.

**Open logs folder** opens `%APPDATA%\DesktopPet\logs` in Explorer. Only that folder can be opened from here.

**Uninstall** (Settings > Apps) removes the program, the Start Menu shortcut, `settings.json`, `state.json`, any `.bad` files, the logs, and the start-with-Windows entries. Your own skin packs in `%APPDATA%\DesktopPet\skins` are kept; if that folder is empty it is removed together with the data folder. A clean-machine uninstall has not been verified.

## Interacting with the pet

| You do | The pet |
|--------|---------|
| Leave it alone | Walks, runs, idles, sits, sleeps, jumps and climbs screen edges, with varied direction and distance. *Unverified on screen.* |
| Click it (no movement) | Looks petted: a heart and a happier pet. Click it four times quickly and it gets annoyed, shakes and runs off briefly (this never hurts it). Right and middle buttons do nothing. |
| Hover the cursor over it | A small heart, at most once every 30 seconds. |
| Move the cursor around while you work | It looks at the cursor and sometimes chases it for a few seconds (same monitor only). |
| Stop using the mouse and keyboard for 3 minutes | It naps. When you come back it stretches and shows a "!" (noticed within about 15 seconds, or at once if you click or hover over it). |
| Press and drag (more than 4 px) | Is picked up, shows the held frame, swings with your cursor and struggles after a few seconds. *Unverified on screen.* |
| Release slowly | Drops and falls. The owl, baby dragon, duck and goose glide down instead (see "Flying"). |
| Flick and release while moving | Flies with your throw velocity, bounces, then lands. A flick toward a screen edge at mid-height can grab the wall for 1-3 s before falling. *Unverified on screen.* |
| Drop it off-screen | Glides to the nearest valid spot. |

The pet lands on the taskbar on any edge (including auto-hide) or the bottom of the work area. Screen edges and gaps between monitors act as walls.

### Playful dodge and reactions

These are covered by automated tests only; nothing here has been seen on screen by a person yet.

- **Playful dodge.** Sometimes, when you click the pet, it hops away instead of being petted. It never dodges twice in a row, so the next click always works. There are at most a few dodges per hour, with at least 5 minutes between them. It is off when Activity is set to Calm, it never dodges while you hold or drag it, and never during a full-screen app.
- **React to time of day.** The pet says "Good morning!" at 06:00 and "It's getting late" at 22:00.
- **React to battery.** On battery power at 20 percent or below, the pet looks sad and says "Low battery, plug in?" once per discharge. PCs without a battery never trigger it.
- **React to open windows.** Off by default. When on, the pet looks curious if three or more new windows open within a few seconds. It never shows a bubble for this, and it does not read what the windows are. When it is on, the pet also looks curious if three or more windows close within a few seconds, again with no bubble and no reading of what the windows are. PRIVACY.md (line 32) names only opened windows, so the count of closed windows is not yet covered by the draft privacy wording and awaits the owner sign-off.
- Reactions stay quiet during full-screen apps and quiet time (also presentations and busy states): the bubble is not shown, though the pet may still make a small gesture.
- Not in this version: reactions to notifications arriving. Notification reactions were left out because Windows offers no privacy-safe way to see them for an app like this one. The owner has not yet acknowledged this deferral; it does not block anything.

See `PRIVACY.md` for exactly what is read (draft wording, not yet approved).

## Sounds

The tray menu item **Play sounds** switches them on and off too. Switching them on plays the pet's voice once; if you hear nothing then, check the Windows volume mixer and the output device. Sounds stay silent while any monitor has a full-screen app, while paused or locked, and in a remote session.

In Settings, Sound, **Test sound** plays the greeting of one of the pets that are out, whatever the switch and the volume slider say (always at the same level); each press takes the next pet. If no pet with a voice is out it uses the first pet's voice, or the cat's when that pet is a skin pack. It starts with a short silence so a Bluetooth or HDMI device that is waking up does not swallow it. The line under the button tells you whether sounds are on or why they are silent (off, volume 0, a full-screen app and the screen it is on, pause or lock, hidden pets, remote session). It also names the Windows default output device and says when that device, or this app in the Windows volume mixer, is muted or at volume 0. The device name is only shown there; it is never written to the log.

If sounds were skipped while they were switched on, the log says how many and why (counts only, totals since the app started). The line is written when the app quits, when Windows logs off or shuts down, and when you press **Open logs folder** (at most five times that way), and only if the count changed since the last line.

Sounds are **off by default**. Turn them on with **Play sounds** in Settings, Sound; the **Volume** slider sets how loud every sound is. All sounds are short, cute chiptune-style sounds made by the app itself (no recorded audio, nothing downloaded). Covered by automated tests only; nobody has listened to them on real speakers yet.

Each built-in pet has its own voice: the cat meows and purrs, the hamster squeaks, the dog gives a small friendly woof, the gecko chirps and the goose honks. The pig, elephant, turtle, duck, rabbit, frog, penguin and owl each have their own call too, and so do the fox (a yip), the red panda (a soft squeak), the panda (a low grunt), the monkey (a chatter) the capybara (a hum), the hedgehog (a snuffle), the sheep (a baa), the otter (a chirp), the axolotl (a bubble blip), the baby dragon (a tiny growl) and the snake (a soft hiss). Your own skin packs have no voice: they keep only the plain sounds (petting chime, eating, landing thuds, the prank grab and the chase catch).

| When | Sound |
|------|-------|
| You pet it (click) | The cat purrs, the goose honks, the others play the petting chime. |
| It eats | The eating chomp (every pet). |
| A speech bubble appears | A small blip. |
| You pick it up | A short squeak. |
| It lands after a fall or a throw | A soft thud; a louder, longer thud for a hard landing. Tiny hops make no sound. |
| You come back after being away (it was napping) | Its greeting: "mrrp-meow", three squeaks, "arf arf", a run of chirps or "honk honk". |
| The cursor prank: it grabs the cursor | A "got it!" blip. |
| The cursor chase ends in a pounce | A springy "boing" (only with Expressive animations on, like the pounce itself). |
| It sleeps | Now and then a quiet snore, about one every 20 to 40 seconds, not every breath. |
| The goose is happy (its heart) | A honk. |
| Now and then while awake | Its call (meow, squeak, woof, chirp or honk): rare, at most once every 5 minutes per pet (usually every 5 to 15 minutes), and with several pets never two calls within the same minute. |

There are no footstep sounds. The app stays silent while a fullscreen app is in front (on any monitor), while the pet is paused, while the PC is locked, asleep or the display is off, in a remote desktop session, and while the pet is hidden. A new sound replaces one that is still playing, and sounds closer together than 0.3 seconds are dropped so they do not keep cutting each other off. Sounds never take the keyboard focus and never block the app. With sounds off the app does no sound work at all; snores and calls are only checked when the pet is already updating, so sleeping stays as cheap as before (while a pet sleeps in its house the app wakes rarely, so it snores less often there).

## Living pet feel

This section describes what the pet does when you leave and come back, when you are idle, and when it reaches your cursor. All of it is covered by automated tests only and is not seen on screen yet. It only runs when **Expressive animations** is on (Settings, Behavior); with it off the pet keeps the plain idle, walk and happy behaviour. The pet uses only the idle time and the cursor position it already reads; neither is stored (not stored, not logged and not sent anywhere).

**Coming back.** The first input after you were away gives a greeting, at most once every 10 minutes, never while the pet is held or hidden by a fullscreen app:

| You were idle for | The pet |
|-------------------|---------|
| Under 5 minutes | Nothing. |
| 5 minutes up to 30 minutes | A small, short happy reaction. |
| 30 minutes up to 4 hours | Happy and excited for a few seconds, and a "Welcome back" bubble. |
| More than 4 hours (or the first input after the app started) | The "Welcome back" bubble only, no excited burst. |

The bubble is skipped when **Speech bubbles** is off, and on **Calm** activity only the emotion shows, never the bubble. The greeting only adds a little affection and never raises an alarm. Two honest limits: after a long screen lock or a PC suspend the pet may show a shorter greeting tier than the real absence, because the greeting uses the longest idle time the pet itself observed; and the happy greeting can be outranked by a higher-priority emotion (for example scared or annoyed) and then not show.

**While you are idle.** After about 60 seconds the pet yawns once, after about 2 minutes it looks sleepy and settles in place, and at 3 minutes it naps as before (5 minutes on Calm, where there is also no yawn). Each step plays once per idle stretch. When you move again the nap ends with a stretch. Hungry and other needs reactions outrank this ladder, and it never runs while the pet is held, falling, chasing or hidden. The steps are checked on the pet's existing slow idle check, so the yawn and the sleepy look can be up to about 15 seconds late.

**Looking at the cursor.** When the pet is awake and resting, it turns to face the cursor, with a dead zone of 150 px so it does not flip back and forth, at most one glance per 8 seconds. It is off while napping, sleepy, held, in a fullscreen app and on Calm. It only flips the picture it already has; it needs a skin with a `fidget_look` or `turn` clip and does nothing without one.

**Pounce and invite to play.** When a chase reaches the cursor the pet jumps (or shows the happy pose) and is excited for about 3 seconds, at most once per chase, under the existing Chase the cursor setting and cooldown. If you then keep the cursor still for 20 seconds and have not typed in the last 5 seconds, the pet sits near it looking curious for up to 15 seconds, then gives up and does not try again for 10 minutes. This shows no bubble and never happens with Chase the cursor off or in a fullscreen app. For the pet reaching a cursor that is above it, see Chase climbing below.

A skin that lacks `fidget_yawn`, `fidget_look`, `fidget_stretch`, `turn` or `jump` falls back silently to a simpler clip (see [SKIN-PACKS.md](SKIN-PACKS.md)). None of this has been seen on screen: it is not seen on screen and rests on automated tests only.

## React to how you work

Settings, Behavior, **React to how you work** (under **Expressive animations**) is on by default. It is greyed out while Expressive animations is off, and with Expressive animations off none of this runs. It is saved in `settings.json` as `"reactToWork": true` or `false`; a missing or unreadable value means on.

The pets notice how you are working, never what you are doing:

- **Peeking at your window.** When a pet has been resting for a while and the same window has been in front for about 20 seconds, the pet walks over to it and sits on its top edge for half a minute or so, glancing down now and then. A flying pet (owl, baby dragon, duck, goose) with **Pets go up onto windows** on flies up to the top edge when a hop cannot reach it (a tall window, not maximized, wide enough to stand on, on the same monitor, not taken by another pet), sits there for the peek and glides down afterwards. If it cannot get onto the top edge (a maximized window, a top that is too high to hop onto, or a top it could not stand on) it sits on the taskbar or the window top below the window's centre and looks up instead. In Whole desktop mode it walks to just outside the window's top-left corner (kept inside the screen) and settles there. Only one pet peeks at a time (the one that has been resting longest; the others carry on), the same window is visited at most once every 5 minutes, even if you switch away and back, and two peeks are at least 2 minutes apart. Switching quickly between windows (Alt-Tab) never sends a pet chasing after them.
- **Busy burst.** When you have been typing or using the mouse in most seconds (70 percent or more) for about 45 seconds, every awake pet gets excited and shows a "!" (at most once every 10 minutes). When a busy stretch of 2 minutes or more ends (about 10 seconds without input) they cheer with a happy pose and a heart (at most once every 15 minutes).
- **Reading.** When the same window has been in front for 8 minutes and you are giving only a little input (some, but in fewer than a quarter of the seconds), one resting pet gets sleepy and naps right where it is (not in the house) for about 3 minutes. It wakes when its nap ends, when a busy burst starts, or as usual when you go away and come back, pick it up or click it. If you stop using the PC completely, the ordinary away nap takes over instead.
- **Break reminder.** After about an hour of near-continuous activity (no pause of 5 minutes or more) every awake pet yawns, stretches and shows a "zzz", once. It does not do this again for 2 hours. There is no pop-up and no notification.

On **Calm** activity only the peek and the break reminder happen; the busy burst and the reading nap are skipped. Nothing here runs while a full-screen app hides the pets, while they are paused or hidden, or while the PC is locked or asleep; a pet that is held, eating, in the house, napping or in the middle of a prank is left alone.

What it reads: the same last-input time the pet already uses for its naps (so only whether any input happened in each second, never which keys or where the mouse was), and how long the same window has been in front (an internal window number, never its title or program name). It adds no timer or wakeup of its own. Nothing is stored or logged, and nothing is sent anywhere.

The peek uses the skin's `sit` and `fidget_look` clips, the cheer `happy`, the break reminder `fidget_yawn` and `fidget_stretch`, and the reading nap `sleep`; a skin without them falls back silently to a simpler clip. This is covered by automated tests only and has not been seen on screen.

## Where your pet walks

Settings, Look, **Where your pet walks** has two choices. It applies to every pet at once, without a restart, and is saved in `settings.json` as `"movement": "taskbar"` or `"movement": "desktop"` (a missing or unknown value means Taskbar and windows).

- **Taskbar and windows** (the default): the pet walks on the taskbar and on the tops of your windows. It falls when there is nothing under it, climbs the screen edges, jumps onto windows and rides a window you move. This is the behaviour described everywhere else in this guide. Jump height depends on the species: the rabbit, frog and fox jump higher (about 1.6, 1.8 and 1.4 times) and so can hop onto taller window tops than other pets; this is a cautious guess not yet seen on screen (ADR 0027).
- **Whole desktop**: the pet walks anywhere on the screen, seen from above. There is no gravity. It picks a spot, walks there in a straight line (sometimes it runs), then rests, sits, sleeps or fidgets right where it is. It stays inside the usable area of the monitor it is on (never over the taskbar) and does not walk to another monitor by itself; drag it there to move it, or click the house on that monitor to call a pet over. It mostly walks over your windows, and now and then it stops to rest standing on the top edge of one (see "Resting on windows" below); it never climbs, jumps, rides a window or falls when a window moves or closes. It is still on top and clicks next to it still go to the window underneath.

In Whole desktop mode:

- **Drag and drop**: the pet stays where you let go (pulled just inside the screen if you drop it partly off it). **Throw**: it slides, slows down, bounces softly off the screen edges and stops. There is no landing thump.
- **Chasing**: it walks straight toward the cursor, up and down too, and stops a little short of it. Pets chase each other the same way. There is no wall climbing for a cursor above the pet in this mode (nothing to climb).
- **Bowl and house**: they stay where they always are; the pet walks over to them to eat, nap in the house or wait by an empty bowl. Clicking the house still calls a pet in or out. A bowl or house on a different monitor is not visited.
- **Icon play and pranks** work as before, and every prank safety rule is unchanged. Icon play still looks for an icon above the pet, walks under it and hops on top; when it is done the pet stays there instead of dropping.
- **Resting on icons**: now and then (about 3 walks in 10; runs never) the pet walks to a desktop icon near it on the same monitor instead of a random spot and rests on it, sitting on top of the icon picture, with its usual idle, sit or sleep of the usual length, then wanders on. This only looks at where icons are: it never moves, selects or opens an icon, it is not a prank and needs no confirmation. It is skipped when the desktop icons are hidden or cannot be read, and for an icon so close to the taskbar or a screen edge that the pet would stick out. Two pets never rest on the same icon. While the pet sits on an icon it covers part of it, so a click there goes to the pet; it moves on after its rest. Icon positions are read at most once every 30 seconds, and only when a walk is about to head for an icon.
- **Resting on windows**: now and then (about 2 walks in 10; runs never) the pet walks to the top edge of an open window on its monitor instead of a random spot, stands on it with its feet on the edge, and rests there with its usual idle, sit or sleep of the usual length, then wanders on. It skips small windows, maximized windows, minimized or hidden ones, windows whose top is so close to the top of the screen that the pet would stick out, parts of a top that another window covers, and Desktop Pet's own windows (settings and so on). Two pets never rest on the same spot. If the window moves, is resized, closes, is minimized or gets covered where the pet stands, the pet ends its rest where it is (it does not fall) and walks on once the window list has been re-read; it does not ride along with a window you drag. It uses the window list the pet already keeps for Taskbar and windows mode: it reads no window titles and adds no timer. Clicks next to the pet still go to the window underneath. This is covered by automated tests only and has not been seen on screen.
- Needs, moods, expressions, speech bubbles, looking at the cursor, the idle naps, pause, hide, fullscreen and virtual desktops behave the same in both modes.

Switching while the pet is out: from Whole desktop to Taskbar and windows, a pet that is not on a floor falls to the nearest floor below it. From Taskbar and windows to Whole desktop, the pet stays exactly where it is; if it was climbing, jumping or falling it just stops there. A pet you are holding switches when you let go.

The same pet art is used for both modes: when it walks mostly up or down it uses its walk animation and keeps facing the way it last faced (on its way to the bowl, the house or an icon play spot it looks at that thing instead). Its own walks always go a little sideways too (never steeper than about 70 degrees), and a pet at a screen edge walks back into the room rather than straight along the edge.

### Flying

Four pets have wings and fly: the **owl**, the **baby dragon**, the **duck** and the **goose**. The other pets and custom skins do not. Settings, Behavior, **Pets go up onto windows** (on by default) switches it: with it off no pet flies up onto a window, a pet already resting on a window glides down when it next chooses what to do, and a pet in the middle of a flight glides down from where it is. It applies at once to every pet. Ordinary hops onto low window tops, and the gliding when you let go of a flyer, do not change. It is saved in `settings.json` as `"reachWindows": true` or `false`; a missing or unreadable value means on.

On Taskbar and windows:

- Now and then, instead of a walk, a flyer standing on the floor flies up to the top of an open window, rests there for about 30 to 90 seconds (it may walk along it, sit or sleep), and glides back down. A flight comes at most once every 4 minutes and is rarer when activity is Calm. It needs a window top at least a little above the pet, not maximized, not too close to the top of the screen, wide enough to stand on, not too far away, and on the same monitor.
- If the window moves, closes or gets covered, the pet heads for where its top is now, or glides down.
- Peeking: a flyer that is resting while you work in a window it cannot hop onto flies up to that window's top edge, sits there for the peek (about half a minute) and glides down afterwards. The usual peek limits stay (one pet at a time, a window at most once every 5 minutes). With the switch off, or if the top does not qualify or the window moves away, it looks up from below as before.
- A flyer never drops like a stone: let go of it slowly, or take away what it stands on, and it glides down. Let go slowly above a window and it glides onto that window; a perched pet that leaves its window glides to the taskbar. A thrown one still tumbles and bounces.
- Pause in the middle of a flight and the pet stays in the air, wings out, until you resume.
- While flying or gliding it does not react to clicks, food or calls; it does once it has landed. A pet resting on a window comes down early when food or its house calls it. No flight starts while a toy is out or a prank is running.

On the whole desktop there is nothing to fall from: a flyer only uses its flying and gliding animation when a walk takes it clearly higher or lower.

This is covered by automated tests only and has not been seen on screen.

### Climbing windows

The **cat, gecko, monkey, red panda and snake** can climb the outside of a window. Other pets and custom skins do not. It follows the same switch as flying, Settings, Behavior, **Pets go up onto windows**: with it off no climb starts, and a pet in the middle of one lets go and falls.

On Taskbar and windows only (never Whole desktop):

- Now and then, instead of a walk, a climber standing on the floor walks to the side of an open window, climbs the outside of that side and steps onto the top corner. At most once every 4 minutes (not in the first minute), rarer on Calm.
- It only tries when the bottom of the window is within a hop of the floor, no other window covers that side, and a wide enough piece of the top is visible at the corner. Maximized windows and the app's own windows are never climbed. No climb starts while a toy or prank is running, or when food, the house or a visit is calling.
- If the window moves, closes or gets covered while the pet is climbing, or the corner is covered when it gets there, it lets go and falls.
- A pet on a window top is still never offered a wall to climb. Climbing the edges of the screen works as before.
- On the top it stays about 30 to 90 seconds, then glides down; it also comes down early when food, its house or the bowl calls it, or when the switch is turned off.
- There is no art for the step onto the top yet, so it shows the ordinary climb animation.
- A window dragged away during a climb is only noticed at the next refresh of the window list, so the pet may follow it a moment before letting go.

This is covered by automated tests only and has not been seen on screen.

## Chase climbing

When **Chase the cursor** is on, activity is not **Calm** and the cursor is above the pet (well above its head, on the same monitor), the pet may climb toward it instead of only walking along the floor. It either hops onto a low window top or walks to the nearest screen edge and climbs it up to the cursor's height, then lets go and drops. Honest limits:

- It is one of the pet's random choices, so it does not happen every time the cursor is above it. The chase repeats at most once per 60 seconds.
- Hops reach only low window tops (about 69 art px of rise), so most climbing happens on screen edges.
- The pet ends beside the edge at the cursor's height, not at the cursor itself.
- It only climbs an edge while no window covers that edge. If a window covers the edge, the pet drops to the floor, the taskbar top or the nearest window top and the chase ends.
- Approaching takes up to 8 seconds and the climb up to 6 seconds, so a chase lasts at most 14 seconds. A normal chase along the floor now also runs for up to 8 seconds; before, it could be cut short by its own cooldown.
- Desktop icons are not climbed to. Free wall-crawling is not built.
- It never happens with Chase the cursor off or Calm activity, while the pet is held or dragged, or while a fullscreen app hides the pet.
- A skin without a `climb` clip shows its idle picture while climbing and falls back silently (see [SKIN-PACKS.md](SKIN-PACKS.md)).

The pet uses only the window positions and the cursor position it already reads. Nothing is stored or logged (not stored, not sent anywhere) and there are no screenshots. This is covered by automated tests only and is not seen on screen yet.

## Windows, fullscreen apps and virtual desktops

- The pet stands on the tops of visible windows (not maximized, minimized, hidden or other-desktop windows), hops onto low window tops on its own, and rides a window if you drag it. When that window closes, minimizes or gets covered it falls (a Win+D burst holds it up for up to 2 seconds first).
- When a fullscreen app (video, game, slideshow) is in front on a monitor, the pet, house and bowl on that monitor hide and come back when the app exits. Other monitors are unaffected.
- The pet follows you to the active virtual desktop.

## Icon play and desktop pranks

**Icon play (read-only).** Every so often (at most about once in 10 minutes at the Normal activity level) the pet walks to one of your desktop icons, hops on, sits for 5 to 8 seconds and pretends to push it. It only looks at where icons are. It never moves, selects, opens or changes an icon. If the desktop is hidden, an icon is covered by a window, or Explorer restarts, the pet quietly skips icon play. Icon play depends on Windows shell interfaces whose layout was taken from the official Windows metadata and has not been confirmed on this PC while running; if they cannot be used the pet simply does not do icon play.

**Pranks are opt-in.** Three pranks exist: moving up to two icons (with a saved undo file and an automatic return after 2 minutes), the pet walking up to the cursor and carrying it off in its mouth for at most 2 seconds, and nudging another window sideways by 12 pixels and back. They are off by default and you can turn each one on in Settings, Pranks. Even when on, a prank only runs while you have left the mouse and keyboard alone for at least 10 seconds, nothing is paused, hidden or locked, no fullscreen app is in front on any monitor, Windows is not busy, the session is local, and (for the cursor and window pranks) no administrator window is in front; the icon prank also needs Auto arrange and Align to grid off and the desktop icons shown (Windows turns Align to grid on by default: right-click the desktop, View, to turn it off, then move one icon a little so the icons are no longer all on the grid). The window prank only picks normal windows that are not maximized, snapped or minimized, and the cursor prank only runs when the cursor is on the same monitor as the pet.

**The cursor prank, step by step.** The cursor never moves on its own: the pet has to go and get it.
- First the pet walks to the cursor (it runs if the cursor is far). On the taskbar and windows it walks along the floor or window top it stands on; if the cursor is above its head but within jump reach, it lines up underneath and jumps straight up to it. On the whole desktop it walks straight to it. While it is on its way the cursor is not touched at all, and any mouse movement, click or key press calls the whole thing off.
- If the pet cannot get its mouth to the cursor from where it is (too high, below it, on another window top, past a screen edge, another monitor), the prank simply does not happen. It also gives up after 12 seconds, or if it misses the jump.
- Only when the cursor is right at the front of its head does it grab it (a small "!"). It holds still in its run pose for a moment (0.15 s), then runs on a few body lengths the way it was facing (or backs away if there is no room), and the cursor travels stuck to its mouth. The run is never faster than the cursor may move (at most 12 pixels per frame), so a large or fast pet carries the cursor a little slower than it normally runs. A cursor grabbed in a jump stops the pet's rise; it floats down with the cursor in its mouth at that same pace and lands.
- Then it lets go: the cursor stays where it was dropped and the pet does a happy pose with a heart. Holding the cursor lasts at most 2 seconds from the grab.
- Moving the mouse even slightly, pressing any key or button, the panic hotkey, Pause, a fullscreen app, locking the PC, hiding the pet or picking it up all make it let go at once. The cursor is never confined and no input hook is used.

**When pranks happen.** A prank you just turned on waits a short warm-up first, so it never fires while Settings is still in front: 45 seconds on Chaotic, 90 seconds on Normal, 3 minutes on Calm (the icon prank also waits this long after every launch). After that the first prank comes the next time you leave the PC alone for 10 seconds. Afterwards each prank waits before it runs again (icons 8, cursor 10, windows 6 minutes on Normal; twice as long on Calm; 4, 5 and 3 minutes on Chaotic), and there is always at least the warm-up time between any two pranks. The status line under each switch says what it is waiting for, for example "Waiting: you're using the PC", "On: next prank in about 4 min" or "Off: desktop icons snap to a grid", and the log file records each change of reason. The pranks were tested with fakes only; the on-PC checks in `docs/ICON-SPIKE.md` were not run before they were made available.

**Consent window.** Turning a prank on the first time opens a confirmation window that describes exactly what it does. The prank stays off unless you choose **Turn on**. It is shown once per prank; Reset to defaults clears the confirmation.

**Restore my icons.** The tray item replays the saved undo file and reports real counts (none, all returned, or some returned and some left alone). It works even when the prank switches are off.

**Panic restores everything.** The panic hotkey, Pause, a fullscreen app on any monitor, locking the PC and a Remote Desktop disconnect all stop any running prank and undo it (icons back, cursor released, window back). Pranks are refused in a remote session.

**Known limits.** Nothing about icon play or the pranks has been seen on screen by the owner. The coordinate origin, grid and auto-arrange detection, cursor handling, remote-session detection, the hidden-icons setting and the window snapping check are assumptions that the spike in `docs/ICON-SPIKE.md` would check; it was not run. If something goes wrong, the panic hotkey and **Restore my icons** put things back. Restoring after a crash trusts the undo file, which a program running as the same user could edit.

## House, bowl and needs

**Show the house** and **Show the food bowl** (Settings, Look) hide either one. A hidden bowl still appears while it holds food, so **Feed the pet** in the tray keeps working. With the house hidden, tired pets nap where they are. **Balloon house** (off by default) floats the house on five balloons: it drifts slowly around the desktop, up to the top of the monitor. When a pet comes close or goes in, the balloons pop and the house drops to the floor or window top below. The balloons grow back one at a time (about 4 minutes for all five) and then it floats again; a pet sleeping inside keeps it on the ground. You can drag the floating house to put it down somewhere else. Clicking the house calls a pet over, also from another monitor.

- A house and a food bowl appear next to the pet the first time you run it. Drag them anywhere on a floor or a window top.
- Click the bowl (or use **Feed the pet** in the tray) to put food out. The pet runs over within about a second, whatever its hunger, and eats with its head in the bowl. Afterwards it looks happy for about 8 seconds and shows a heart, and says "Yum!" when speech bubbles are on and it is not hidden or paused. If the pet is asleep in the house, the food brings it out.
- A cat that has just eaten gets hungry again after about an hour awake. It says "I'm hungry" once, then walks to the empty bowl and sits by it from time to time until you feed it.
- Click the empty house to call the pet in: it runs over and sleeps inside, and you can see its sleeping head in the doorway with "Zz" above the roof. Click the house again to bring it out with a stretch. (If you never click it again it comes out by itself after an hour.)
- Now and then, when the pet would otherwise doze off where it is, it walks to the house instead and naps there for 30 to 90 seconds (at most once every 10 minutes, never on Calm). When it is tired it also goes into the house and sleeps until rested.
- Hunger, energy and happiness slowly change what the pet chooses to do. They carry over when you quit; while the app is closed they change only a little (capped at 8 hours at half speed), and the pet never gets punished or dies.
- Quitting from the tray menu makes the pet ask with a small speech bubble: click **Bye!** to quit or **Stay** to keep it (it also stays if you ignore it for 8 seconds). If the pet cannot show the bubble, the regular quit dialog appears instead.

## Toys

Three toys live in the tray menu. There is no Settings switch: a toy only comes out when you pick it.

**Ball (Throw a ball).** A small ball appears next to a pet, on that pet's monitor, and pops up into the air. You can drag and throw it like the pet (a quick click makes it hop). With **Taskbar and windows** it falls and bounces on the taskbar and on window tops; with **Whole desktop** it slides, slows down and bounces off the edges of the screen. It always stays on the monitor it was thrown on. Every pet on that monitor races to it; the first to reach it picks it up in its mouth and carries it back toward your cursor (on the taskbar: to the spot below the cursor it can walk to), then drops it. The other pets chase the carrier for a few seconds and then give up. A pet that cannot reach the ball (for example it lies on another window top) does not race. If nobody touches the ball for 5 minutes it disappears. The ball can be clicked and dragged, but only its own round shape catches the mouse; clicks next to it reach the window below.

**Laser pointer.** A small red dot follows your cursor smoothly, a little below and to the right of it. It never catches clicks and never moves your real cursor. Pets on the dot's monitor chase it and pounce: on the taskbar they run under it and jump when it is within reach; on the whole desktop they run to it and pounce on the spot. It turns off after 60 seconds, when you pick the item again, or with the panic hotkey. It never starts the cursor prank.

**Treats (Give a treat).** A treat drops from the top of the screen above the hungriest free pet, which catches it, eats it (eat pose), looks happy with a heart, and gets a little less hungry. Treats do not replace the bowl: they do not fill it or count as a meal. You can give 3 treats an hour; after that the item reads "Give a treat (full for now)" until the oldest treat is an hour old. The count restarts when the app restarts.

**Sounds.** With **Play sounds** on, the ball squeaks softly when it bounces hard or is caught, a treat crunches, and a pounce on the laser dot makes a tiny excited chirp. The usual sound limits apply.

**Safety.** Toys hide during full-screen apps and while paused, and come back afterwards. The panic hotkey and **Hide pet** put every toy away. While any toy is out the desktop pranks, the window peek and the reading nap wait (a prank already running is stopped and put back first), and pet-to-pet play holds off. With no toy out the toys use no CPU at all; while one is out the pets animate at their normal moving frame rate.

**Known limits.** The toys are verified by automated tests only and were not seen on screen by a person. A pet that is held, eating at the bowl, sleeping or napping does not join in.

## Multiple pets

By default you have one pet, exactly as before. Nothing adds a second pet for you, and an existing install keeps one pet (the file `pets.json` is not created until you add a pet). Extra pets are opt-in.

- **Add pet.** Open Settings and expand **Pets**. You can have up to 5 pets. The section is hidden if the limit is 1. Each added pet has its own name, its own skin, its own hunger, energy and happiness and its own position. **The first pet stays** the original one: it cannot be removed. Its name can be changed at any time, also when it is your only pet.
- **Remove.** Removing an added pet asks for confirmation and takes only that pet away.
- **Pets play together.** With **Pets play together** on (the default, see [Pets play together](#pets-play-together)) the pets play tag, play-fight, groom each other, nap side by side and share the bowl. With it off (or Expressive animations off) the old one-way chase remains: when you have been idle for a few seconds one pet may chase another pet and then rest.
- **One shared bowl and one house.** All pets share the single food bowl (one portion) and the single house (one sleeper at a time). Without bowl sharing only one pet eats the portion and a second hungry pet waits beside the bowl. A tired pet that cannot get into the house naps where it is.
- **Extras are simpler.** Only the first pet can ride a moving window or play with desktop icons. An added pet can pick the built-in cat, the hamster, the dog, the gecko, the goose or any skin pack, so two cats or a cat, a hamster and a gecko can be out together.
- **Per pet, with some sharing.** The pet feel of [Living pet feel](#living-pet-feel) (return greeting, idle ladder, looking at the cursor, pounce) and the chase climbing run for each pet separately, and only one pet speaks the welcome-back bubble. Each pet reads the idle and cursor state on the same shared check cadence, so extra pets add no extra wake-ups of their own.
- **Safety gates apply to every pet.** A fullscreen app on one monitor hides only the pets on that monitor, and the panic hotkey and the tray hide switch hide all pets at once. Opt-in pranks are off unless you turn them on, and the same gates stop them.
- **Where it is stored.** `pets.json` in your data folder holds the added pets' names, skins, positions and needs. It stays on your PC and is never sent anywhere. It is not created while you have one pet.
- **Idle CPU.** The goal is at most 0.5 percent of total machine CPU with the maximum number of pets. The limit of 3 is the provisional value: the multi-pet measurement was not run (the PC was not in a state that accepts it), so the maximum was not measured in the real app and that goal is not yet shown.

This feature is verified by automated tests only (unit tests and source-scan guards). It was not seen on screen: the manual checks for it were skipped. Nothing about it is released yet.

## Pets play together

Settings, Behavior, **Pets play together** (under **Expressive animations**) is on by default. It is greyed out while Expressive animations is off, and with Expressive animations off, with it off, or with only one pet out, none of this runs. It is saved in `settings.json` as `"petsPlayTogether": true` or `false`; a missing or unreadable value means on.

Two pets start playing only when both are awake and resting (idle), fairly close to each other (within about five and a half pet widths, on the same floor in Taskbar and windows mode), and the same two pets have not played in the last 2 minutes. After any game there is a short break of about 20 seconds before the next one starts. Nothing starts while a pet is held, eating, sleeping in the house, climbing, peeking at your window or taking a reading nap, in the middle of a prank or chasing the cursor, or while a toy is out.

- **Tag.** One pet runs after the other, which runs off. When it catches up (touches it), the caught pet bounces with a "!" and becomes the chaser, and the other runs off. They swap like this twice, then both sit down facing each other for a rest. Tag replaces the old one-way chase between pets and, like it, needs **Chase the cursor** on. It works in both movement modes (in Whole desktop mode they also run up and down).
- **Play-fight.** The two walk toward each other, then wiggle and bounce facing each other (the struggle and jump poses) and run apart. A goose always wins: it stays and looks pleased while the other runs off.
- **Grooming.** One pet walks up to the other and licks it (the eating pose, facing it) while the groomed pet sits and looks happy with a heart.
- **Cuddle nap.** A sleepy pet walks over to a pet that is sleeping where it is (not in the house) and lies down next to it; both nap facing each other for about a minute.
- **Bowl sharing.** When there is food and two pets are hungry, the second one eats next to the first instead of waiting. The goose eats first: when the goose holds the bowl the other joins once it has started eating, and a hungry goose is always the one invited to share.

On **Calm** activity only grooming, the cuddle nap and bowl sharing happen. Species have their own flavour: the dog starts tag and play-fights most often, the cat grooms the most, and the hamster and the gecko are groomed the most. Skin packs behave neutrally.

Nothing here runs while a full-screen app hides the pets, while they are paused or hidden, or while the PC is locked or asleep. Picking a pet up, a full-screen app, the pause or turning the switch off ends a game at once. It adds no timer and no wakeup of its own: it is checked every few seconds on ticks that already run. The games use only poses every pet already has (walk, run, sit, sleep, eat, happy, struggle and jump), so no skin needs new art; a skin without one of them falls back to a simpler pose.

Riding (a hamster or gecko hopping onto a dog's or goose's back) was planned but left out: every pet is drawn at the same size, so the "small" rider would be as big as the carrier and the pair would look like two stacked pets.

This is covered by automated tests only and has not been seen on screen.

## Multiple monitors and DPI

The pet is sized for the monitor it is on, and moves between monitors with different scaling. Two-monitor behavior is implemented but not yet checked on real hardware.

## Sleep, lock, display changes and Explorer restarts

The pet pauses itself while the PC is suspended, locked or the display is off, and re-checks its position afterwards. It does the same after resolution or DPI changes and after Explorer restarts. This is covered by an automated smoke test (`scripts\ovl06-smoke.ps1`) but real-world checks (Win+L, sleep, Explorer restart) are *unverified*.

## Where your data lives

Everything is under `%APPDATA%\DesktopPet`:

| File / folder | Purpose |
|---------------|---------|
| `state.json` | Last pet position. Deleting it puts the pet back at the bottom right of the primary monitor. |
| `settings.json` | Settings (written by the settings window). |
| `pets.json` | Only when you add pets: the added pets' names, skins, positions and needs. Local only, never sent anywhere. Not created while you have one pet. |
| `skins\` | Your custom skin packs, one folder each. |
| `logs\` | Log file. Check here if something is rejected or misbehaves. |

A corrupt or too-new file is renamed to `.bad` and defaults are used; nothing is overwritten.

## Choosing a pet type

The app comes with twenty-four pets. The first five are the calico **cat** (the default), a golden **hamster**, a small shiba-like **dog**, a yellow, spotted leopard **gecko** and a white **goose**. Open Settings and pick one in the **Skin** list: **Cat (built-in)**, **Hamster (built-in)**, **Dog (built-in)**, **Gecko (built-in)** or **Goose (built-in)**. The pet changes at once and your choice is saved. With several pets (see [Multiple pets](#multiple-pets)) each added pet has its own list in the **Pets** section, so every pet can be a different animal.

- All five behave the same way: they walk, run, sit, sleep, climb walls, eat from the bowl and react to being picked up. Each has its own poses for these.
- The **hamster** is smaller than the cat. Its jump is a low hop: it travels through the air like the cat, but its pose is a small hop. Its happy move is stuffing a seed into its cheek pouches; it also washes its face and sleeps flat on its belly.
- The **dog** wags its tail and hops on its front paws when it is happy, does a play bow when it stretches or gets excited, and scratches behind its ear.
- The **gecko** is long and low, with a big round head and a wide smile. Its happy move is a grin with a wagging, curling tail. It licks its own eye, does little push-ups when excited, waves its tail when scared, basks propped up on its front legs, sleeps sprawled on its belly or curled up with its tail round its front, catches a mealworm when it eats and climbs walls flat against them. Asleep in the house, its smiling head shows in the doorway.
- The **goose** is a round white goose with a long neck, an orange beak and orange webbed feet, and a cheeky look. It waddles from side to side when it walks. Its happy move is a honk with its neck stretched forward and its beak open; when excited it honks and flaps both wings. It hisses with its neck low when grumpy, ruffles its feathers, preens its wing, sleeps with its head tucked under a wing or its neck curled on its back, pecks up corn when it eats, spreads its wings when it jumps or is thrown, and flaps its way up walls with its feet paddling. Asleep in the house, its long neck and head poke out of the doorway.
- **Eight more (0.4.0):** the **pig** (slow, loves a mud roll), the **elephant** (big ears, sprays water), the **turtle** (very slow, hides in its shell, never runs or jumps), the **duck** (waddles and dabbles), the **rabbit** (quick, jumps a lot), the **frog** (hops, sits, catches flies), the **penguin** (waddles, belly-slides) and the **owl** (sleeps mostly from 8:00 to 18:00). They have been checked on preview sheets and by tests, not on screen.
- **Five more (0.5.0):** the **fox** (fast, pounces), the **red panda** (climbs a lot, naps curled in its tail), the **panda** (slow, sits and sleeps a lot), the **monkey** (climbs and jumps the most) and the **capybara** (very calm, mostly sits). They have been checked on preview sheets and by tests, not on screen.
- **Six more (0.6.0):** the **hedgehog** (small, short quick scurries, never climbs, balls up when scared), the **sheep** (gentle walker with small hops), the **otter** (playful, runs, rolls over as a fidget), the **axolotl** (slow, mostly sits and stares, smiling), the **baby dragon** (climbs, hops, sleeps a lot; it never flies) and the **snake** (no legs, it slithers, coils to rest and winds up walls). They have been checked on preview sheets and by tests, not on screen.
- All pets except the cat are installed with the app as packs. Nothing is copied into your skins folder, and your own skins cannot replace them. If an install is missing one of them, the cat is used instead and you see a short notice; an added pet uses the first pet's choice instead.

The hamster, the dog, the gecko and the goose were checked on rendered preview sheets and by automated tests, not yet on screen.

## Custom skins

A skin is a folder with a `pack.json` and PNG sprite strips. See [SKIN-PACKS.md](SKIN-PACKS.md) for the full author guide and `examples\example-pack` for a working pack.

**Candidate expressive pack.** The repository also holds `assets/builtin-pack-v2`, a version 2 skin with moods and extra poses. It is a candidate, not the default, and it has not been checked on screen. To try it, copy its contents into a new folder inside the skins folder (below), press **Refresh** and pick it; remove the folder to go back.

To use a pack: put its folder inside `%APPDATA%\DesktopPet\skins` (the folder name is 1 to 32 characters: lowercase letters, digits, underscore or hyphen), open Settings, press **Refresh** (or **Open skins folder** to get there), and pick the skin. A pack that fails validation is refused with the first reason shown and your previous skin stays. If a saved skin later becomes invalid, the built-in cat is used for that session and your choice is kept, so fixing the pack restores it.

Developers can still set an environment variable and restart; it overrides the picker and locks it:

```
set DESKTOPPET_PACK_DIR=C:\path\to\my-pack
```

Unsafe or malformed packs are rejected and the built-in cat is used instead. The built-in cat (the art in `assets/builtin-pack-v3`) has its own run, jump, sit, sleep and struggle poses and mood idles; actions it has no art for, such as climb, reuse other frames.

## Troubleshooting

**The pet disappeared.**
1. Check Task Manager for `DesktopPet.exe`. If it is not running, start it again (it does not autostart).
2. If it is running, it may be hidden because a fullscreen app is in front on its monitor (it comes back when the app exits), or asleep inside its house (click the house to wake it).
3. Look at the newest file in `%APPDATA%\DesktopPet\logs`. Crashes and unexpected failures are now logged there (no window titles or input are ever logged). Report what you find.

**The pet is frozen.** Open the tray menu; if it says *Resume*, click it. Also click the pet once, which clears a stuck system-pause.

**A skin did not load.** Read the log in `%APPDATA%\DesktopPet\logs`; every rejection reason is written there.

## Developer switches (environment variables)

| Variable | Effect |
|----------|--------|
| `DESKTOPPET_PACK_DIR` | Load a custom skin pack from this folder. |
| `DESKTOPPET_DATA_DIR` | Use this folder instead of `%APPDATA%\DesktopPet`. Use it for tests so your real data is untouched. |
| `DESKTOPPET_PROBE=1` | Log taskbar/work-area diagnostics (`PROBE` lines) for auto-hide checks. |
| `DESKTOPPET_SHELL=none` | Use a null desktop shell: the app never reads or writes the real desktop icons. Used by every smoke script and the idle-CPU run. |
| `DESKTOPPET_REST_ONLY=1` | Pet only idles, sits and sleeps. Used only by the idle-CPU measurement; do not set it normally. |

Handy scripts in `scripts\`: `measure-idle-cpu.ps1 -RestOnly` (idle CPU gate, limit 0.5%), `ovl06-smoke.ps1` (survival smoke test), `free-roam-smoke.ps1 [-Movement desktop|taskbar]` (on-screen check of where the pet walks: work area, up and down spread, jitter, corners), `check-single-instance.ps1`, `pack.ps1`.

## Not available yet

Desktop icon play is live and read-only (see Icon play and desktop pranks). The opt-in pranks can be turned on in Settings; they were tested with fakes and not checked on a real PC (see Known limits there). Start with Windows stays disabled until it is verified on an installed copy, and a clean-machine install and uninstall has not been verified.

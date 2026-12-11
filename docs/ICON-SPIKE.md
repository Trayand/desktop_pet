# Icon, cursor and window spike: owner checklist

## Why this exists

The desktop-icon, cursor and window pranks use Windows shell tricks that nobody has proven safe on a real Windows 11 PC yet. This spike is the test for them.

**The spike has not been run.** The owner made all three pranks available on 2026-12-11 without it, knowing these checks were never done. Each prank is still off by default and runs only after the user turns it on and confirms the consent window, and it is still stopped by the panic hotkey, Pause, fullscreen, lock and idle rules. Running the spike is still useful to find problems; every result below is empty until you fill it in.

## Safety first: use a second account

Windows 11 Home has no Sandbox, so use a throwaway second account. Nothing in the app needs this spike to run.

1. Settings, Accounts, Other users, Add account. Make a standard (not administrator) local account named something ending in `_petspike`, for example `pet_petspike`.
2. Sign in to it. Put exactly five test shortcuts on its desktop (new text files are fine). Keep the desktop under 50 items.
3. Turn OFF View, Auto arrange icons, and View, Align icons to grid, unless a step asks otherwise.
4. Copy this repository to that account (or build it from there).

The write steps refuse to run in any other account. They also refuse if the consent variable is missing or if the desktop has more than 50 items. Everything is logged to `%LOCALAPPDATA%\DesktopPetSpike\spike-<timestamp>.txt` and prints only item numbers and short 8-character codes, never file names, window titles or paths.

## The consent sentence

Before any W, C or T step, in the test account's PowerShell window, type:

```
$env:DESKTOPPET_SPIKE_CONSENT = 'I-UNDERSTAND-THIS-MOVES-ICONS'
```

It only lasts for that window. Read-only steps do not need it.

## How to run a step

From the repository folder:

```
powershell -ExecutionPolicy Bypass -File scripts/spike-icons.ps1 -Step S0
```

`-CheckOnly` shows what would be refused for the current account and runs nothing.

## Order

1. Read-only first, any account: S0, S1, S2, S3, S4. These never write. S3 asks you to restart Explorer, so do S3 in the test account.
2. Then only in the `_petspike` account: W1, W2, W4, W5, C1, C2, T10.
3. NOTES prints the manual-only checks (W3, P1, P2, P3, C3, T9) and a results template.

Every write step first restores anything left over from an earlier run, writes a journal before it moves anything, and restores in a finally block. If a step is killed, run any write step again and it restores first.

## What PASS and FAIL look like

| Step | What it checks | PASS | FAIL |
|------|----------------|------|------|
| S0 | Snapshot dump, coordinate hypotheses H1-H3 | A snapshot is read; you judge that the listed positions match where the icons really are | No snapshot (failure kind printed), or positions match no hypothesis |
| S1 | Read speed | ReadPosition p95 within 10 ms, ReadSnapshot within 20 ms | Over budget or failing |
| S2 | Show desktop icons toggle | Hidden reads true when off and false when on, clean failure kind meanwhile | Wrong value or a crash |
| S3 | Explorer restart | Failure kind leaves None then returns to None without restarting the tool | Never recovers |
| S4 | Align to grid | SnapToGrid flips with the toggle, or the grid check catches it | Neither notices (the app already fails closed, so this is INFO) |
| W1 | One icon +48 px | Write read back, holds 5 s, restores to the original spot | Not read back, drifts, or not restored |
| W2 | 30 writes at 10 Hz | No failures, p95 within 20 ms, flicker score 2 or less | Failures, slow, or visible flicker |
| W4 | Auto-arrange on | Detected as on, zero writes attempted, setting unchanged | Not detected, or a write happened |
| W5 | Crash replay | Run with `--crash`: next run restores the icon first | Icon stays moved |
| C1 | Cursor move vs idle time | 10/10 moves, last-input tick unchanged | Moves fail or the tick changes |
| C2 | Cursor move, other app foreground | 10/10 moves | Moves refused |
| T10 | Elevated window | SetPosition is Denied | Moved or other result |

To run W5 crash mode: `dotnet run --project tools/IconSpike -c Release -- --step W5 --crash`. For T10, open an elevated Notepad in the test account, note its window handle, and pass `--hwnd <number>` the same way.

## Verdict rules

- A prank is proven only if every matching step PASSes, on a real run, and you have looked at the results yourself.
- Any FAIL, any surprise, or any step you could not run means that prank is not proven; consider switching its constant back to `false` (below).
- Mixed results (for example W1 passes, W5 fails) mean it is not proven.
- Re-run after a Windows feature update, since shell internals can change.

## Results template

| Step | PASS/FAIL | Date | Notes |
|------|-----------|------|-------|
| S0 |  |  |  |
| S1 |  |  |  |
| S2 |  |  |  |
| S3 |  |  |  |
| S4 |  |  |  |
| W1 |  |  |  |
| W2 |  |  |  |
| W3 |  |  |  |
| W4 |  |  |  |
| W5 |  |  |  |
| P1 |  |  |  |
| P2 |  |  |  |
| P3 |  |  |  |
| C1 |  |  |  |
| C2 |  |  |  |
| C3 |  |  |  |
| T9 |  |  |  |
| T10 |  |  |  |

If S0 reports the shell as unsupported, the hand-written shell interface layouts are not yet confirmed in the app code (ShellIds.LayoutsConfirmed). That is a separate code decision for the developer, not something the spike fixes.

## The verified constants

Only a human edit changes these constants; the spike tool never does. They live in `src/DesktopPet.Core/Prank/PrankVerification.cs`. Since 2026-12-11 all three are `true` by owner decision, without the spike. Setting one back to `false` and rebuilding makes that prank unavailable again (Settings shows "Off: not verified on this PC yet"). The table lists what the spike would need for each:

| Constant | Needs |
|----------|-------|
| `IconsVerified` | W1, W4 and W5 pass, plus journal replay on startup and TaskbarCreated handling |
| `CursorVerified` | C1, C2 and C3 pass |
| `WindowsVerified` | T9 and T10 pass |

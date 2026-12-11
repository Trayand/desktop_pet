# Skin Pack Author Guide

## Overview

A skin pack is a folder with a `pack.json` manifest and one PNG sprite strip per animation. You can make a pack with an image editor and a text editor; no code changes are needed. The app validates every pack before using it, and anything unsafe or malformed is rejected.

See `examples/example-pack` for a working pack.

## Folder layout

```
my-pack/
  pack.json
  idle.png
  walk.png
  held.png
  sleep.png     (optional extra animation)
```

PNG files may live in subfolders (for example `art/idle.png`) as long as they stay inside the pack folder.

## pack.json reference

| Field | Type | Required | Default | Limits |
|-------|------|----------|---------|--------|
| `schemaVersion` | integer | yes | - | `1` or `2` (versions 1 and 2 are accepted; 3 and later are rejected). See Schema version 2 below |
| `name` | string | no | none | Up to 40 characters |
| `frameWidth` | integer | yes | - | 1 to 128 pixels (exactly 64 for schema 2) |
| `frameHeight` | integer | yes | - | 1 to 128 pixels (exactly 64 for schema 2) |
| `facesLeft` | boolean | no | `false` | - |
| `animations` | object | yes | - | 3 to 32 entries; must include `idle`, `walk`, `held` |
| `variants` | object | no | none | Schema 2 only. See Schema version 2 below |

Each entry in `animations` (key = animation name) has:

| Field | Type | Required | Default | Limits |
|-------|------|----------|---------|--------|
| `file` | string | yes | - | Relative path to a `.png`, up to 260 characters |
| `fps` | number | yes | - | Above 0 and at most 60 |
| `loop` | boolean | no | `true` | - |

`fps` is required, while `loop` is optional and defaults to `true` when omitted. This is a documented deviation from the original rule that each animation declares both. Unknown extra fields are ignored.

Animation names use 1 to 32 characters from `a-z`, `0-9`, `_` and `-`.

## Strip format

Each animation is a single PNG holding all frames side by side in one horizontal row, left to right.

- Every frame has the same size, declared once for the whole pack with `frameWidth` and `frameHeight`.
- The PNG height must equal `frameHeight`.
- The PNG width must be a whole multiple of `frameWidth`.
- Frame count = sheet width / `frameWidth`.

Worked example: `frameWidth` 64, `frameHeight` 64 and a `walk.png` that is 256 x 64 pixels gives 256 / 64 = 4 frames. A 200 x 64 image is rejected because 200 is not a multiple of 64.

Use transparency for the background. Alpha should be strictly 0 (fully transparent) or 255 (fully opaque); the pet window does not support soft edges.

## Required and optional animations

Every pack must declare `idle`, `walk` and `held` (the minimum set). `idle` plays when the pet rests, `walk` while it moves, and `held` while you drag it.

You may add other animations with any valid name. Extra animations are never required. The app understands these optional names, and draws a fallback when your pack does not declare one:

| Animation | When missing, the app draws |
|---|---|
| `run` | `walk` at 1.6x the frame rate |
| `sit` | `idle` |
| `sleep` | the first `idle` frame, held still (frame 0, so keep it eyes-open) |
| `jump` | the first `idle` frame, held still |
| `climb` | the first `idle` frame, held still |
| `fall` | the first `held` frame, held still |
| `struggle` | the first `held` frame, held still |
| `happy` | `idle` |
| `annoyed` | `struggle`, else the first `held` frame held still, else the first `idle` frame |
| `nap` | `sleep`, else the first `idle` frame held still |
| `eat` | `sit`, else `idle` |

The pet works fine without `happy`, `annoyed`, `nap` and `eat`; no new strips are required.

Any other name the app asks for that you do not declare falls back to `idle`. Shipping the strip replaces the fallback with no code change.

## Facing and mirroring

The app moves the pet left and right. Set `facesLeft` to `true` if your art is drawn facing left; the app then mirrors the art when the pet walks right. If your art faces right, leave it `false` (the default).

## Limits

| Limit | Value |
|-------|-------|
| Frame width / height | 1 to 128 pixels |
| Sheet (PNG) width | 2048 pixels |
| PNG file size | 1 MB (1,048,576 bytes) |
| Frames per animation | 32 |
| Animations per pack | 32 |
| `fps` | above 0, at most 60 |
| `pack.json` size | 64 KB |
| Animation name length | 32 characters |

## Path and security rules

Packs are untrusted input. A `file` path is rejected if it:

- is absolute, starts with `/` or `\`, or contains a drive letter or any `:` (this also blocks NTFS streams);
- is a network (UNC) path such as `\\server\share`;
- contains a `..` segment or otherwise resolves outside the pack folder;
- is not a `.png` file, or is not a real PNG image;
- passes through a symlink or junction inside the pack folder;
- contains control characters or is longer than 260 characters.

Only PNG is supported. The validator only reads your pack; it never modifies or deletes files.

## What happens when a pack is rejected

- Every problem is written to the log file in the `logs` folder under the app's data folder (`%APPDATA%\DesktopPet`).
- One tray notification tells you the pack was rejected.
- The built-in pet is used instead.

## Trying a pack

Set the environment variable `DESKTOPPET_PACK_DIR` to your pack folder and restart the app:

```
set DESKTOPPET_PACK_DIR=C:\path\to\my-pack
```

## Choosing a skin in the app

1. Put the pack folder inside `%APPDATA%\DesktopPet\skins`. The folder name must be 1 to 32 characters: lowercase letters, digits, underscore or hyphen.
2. Open Settings from the tray menu and press **Refresh** (or **Open skins folder** to reach the folder).
3. Choose the skin in the Skin list.

The Skin list starts with the pets that ship with the app: **Cat (built-in)** (the default, no skin), then **Hamster (built-in)**, **Dog (built-in)**, **Gecko (built-in)** and **Goose (built-in)**. Settings and `pets.json` store these four as `builtin:hamster`, `builtin:dog`, `builtin:gecko` and `builtin:goose`, read in place from the app's `assets\builtin-pack-hamster`, `assets\builtin-pack-dog`, `assets\builtin-pack-gecko` and `assets\builtin-pack-goose`. A skin folder name can never contain `:`, so your own packs never collide with or replace them.

If the pack fails validation it is refused, the first reason is shown and the previous skin stays. If a saved skin is no longer valid at startup, the built-in pet runs for that session and the saved choice is kept, so fixing the pack restores it. `DESKTOPPET_PACK_DIR` is a developer override: it takes precedence and disables the picker. No pack is ever executed; a pack is art and a manifest only.

## Author tool

`tools/DesktopPet.PackTool` previews and validates packs. It is a tool you run from a copy of the repository (with the .NET SDK); it is not part of the installer or any release.

### Validate

```
dotnet run --project tools/DesktopPet.PackTool -- validate C:\path\to\my-pack
```

`validate` uses the app's own validator and loader and then decodes every animation strip with the same strict decoder the app uses, so a damaged PNG is found even when its header looks fine. Each problem is printed with the file and a suggested fix, followed by the number of ignored variant entries (unknown action keys or emotion names).

A soft alpha warning means a strip has pixels that are neither fully transparent nor fully opaque. It is a warning, not a failure: threshold alpha at 128 and export again.

### Preview

```
dotnet run --project tools/DesktopPet.PackTool -- preview C:\path\to\my-pack
dotnet run --project tools/DesktopPet.PackTool -- preview C:\path\to\my-pack --out C:\path\to\page.html
```

`preview` checks the pack the same way and, if it passes, writes one self-contained offline HTML page (by default `<folder-name>-preview.html` beside the folder). Open it in a browser yourself. It shows every animation moving at its frame rate, each whole strip, what the app would play for every action in every emotion (including fallbacks and skipped actions) and all variant candidates. Where several weighted looks match, all are listed and one is drawn. Clips that play once repeat on the page. An existing file that is not a preview page is never overwritten.

You can also drag a pack folder onto the built `DesktopPet.PackTool.exe` (after `dotnet build tools/DesktopPet.PackTool`, in its `bin` folder). That runs `preview`.

### Exit codes

| Code | Meaning |
|------|---------|
| 0 | success (warnings allowed) |
| 1 | the pack has problems, or the command failed |
| 2 | wrong usage |

### Importing a Shimeji-format folder

`import-shimeji` makes a new pack from an unzipped Shimeji-format folder. It is experimental and has limits; read [SHIMEJI-IMPORT.md](SHIMEJI-IMPORT.md) first.

## Editor validation

Add a `$schema` line to `pack.json`, or map the file in your editor, to `schema/pack.schema.json` to get completion and error squiggles. The schema is a convenience only: the app's own validator is authoritative and also checks the PNG files, so a pack that passes the schema can still be rejected.

## Common errors

| Message | Fix |
|---------|-----|
| `required animation "idle" is missing` | Declare `idle`, `walk` and `held` |
| `schemaVersion 3 is not supported (this app reads versions 1 and 2)` | Set `schemaVersion` to `1` or `2` |
| `frameWidth 200 must be between 1 and 128` | Use frames of at most 128 x 128 |
| `animation "x" fps 0 must be above 0 and at most 60` | Use a valid `fps` |
| `height 48 does not match frameHeight 64` | Make the PNG height equal `frameHeight` |
| `width 200 is not a whole multiple of frameWidth 64` | Make the strip width a multiple of `frameWidth` |
| `path must not contain '..'` | Use a path inside the pack folder |
| `file is missing` | Check the file name and path |
| `file must be a .png` | Export as PNG |

## Schema version 2 (variants and emotions)

Schema version 2 lets a pack offer several looks for one action and pick the look by the pet's mood. It is optional: a version 1 pack keeps working exactly as before, and this app reads versions 1 and 2 (3 and later are rejected).

Status of the art: the expressive art described here is generated by the in-repo ArtGen tool and can be replaced by any pack you make. It is a candidate pack at `assets/builtin-pack-v2` and it is not the default pet. The default pet is the side-view calico from `assets/builtin-pack-v3`. The candidate has only automated structural tests and has not been checked on screen.

### Trying the candidate pack

Expressive visuals (emotion idles, variants, grab, throw and landing poses) appear only when a version 2 pack is loaded. The shipped built-in pet is itself a version 2 pack (`assets/builtin-pack-v3`, approved by the owner), so it shows such poses without any copying. To try the candidate:

1. Create a new folder inside `%APPDATA%\DesktopPet\skins` (for example `calico`; the name rules are in Choosing a skin in the app).
2. Copy the contents of `assets/builtin-pack-v2` (the `pack.json` and the PNG strips) into that folder.
3. Open Settings, press **Refresh** and choose the skin.

To go back, choose the built-in skin and remove the folder. `DESKTOPPET_PACK_DIR` also works, but it is only a development override for scripts.

### What changes in pack.json

Set `"schemaVersion": 2`, set `frameWidth` and `frameHeight` to exactly 64 (version 1 packs keep their 1 to 128 range), and add an optional top-level `variants` object. A variant points at an animation you already declared in `animations`; it does not declare a new strip.

```
{
  "schemaVersion": 2,
  "name": "Example",
  "frameWidth": 64,
  "frameHeight": 64,
  "animations": {
    "idle":      { "file": "idle.png",      "fps": 4,  "loop": true },
    "walk":      { "file": "walk.png",      "fps": 8,  "loop": true },
    "held":      { "file": "held.png",      "fps": 1,  "loop": true },
    "idle_sad":  { "file": "idle_sad.png",  "fps": 4,  "loop": true },
    "idle_calm": { "file": "idle_calm.png", "fps": 4,  "loop": true },
    "jump_ant":  { "file": "jump_ant.png",  "fps": 12, "loop": false },
    "land":      { "file": "land.png",      "fps": 12, "loop": false }
  },
  "variants": {
    "idle": [
      { "animation": "idle",      "emotion": "neutral", "weight": 70 },
      { "animation": "idle_calm", "emotion": "neutral", "weight": 30 },
      { "animation": "idle_sad",  "emotion": "sad",     "weight": 100 }
    ],
    "jump_ant": [ { "animation": "jump_ant", "emotion": "neutral", "weight": 100 } ],
    "land":     [ { "animation": "land",     "emotion": "neutral", "weight": 100 } ]
  }
}
```

Each variant entry has `animation` (a name from `animations`), `emotion` (one of the nine names below, exact lowercase) and `weight` (a whole number from 1 to 100; a higher weight is picked more often among the entries that match the current mood).

The action keys of `variants` come from a closed set of 25 names: `idle`, `walk`, `run`, `sit`, `sleep`, `jump`, `jump_ant`, `land`, `land_hard`, `fall`, `thrown`, `grabbed`, `dangling`, `struggle`, `held`, `turn`, `fidget_look`, `fidget_yawn`, `fidget_stretch`, `fidget_tail`, `happy`, `annoyed`, `nap`, `eat`, `climb`. The emotion names are `neutral`, `happy`, `sad`, `sleepy`, `excited`, `grumpy`, `scared`, `curious`, `lonely`.

The new action names (`jump_ant` is the short crouch before a jump, `land` and `land_hard` the landing, `thrown` the flight after a throw, `grabbed` the first moment of a grab, `dangling` the hang while held, `turn` the change of direction, and the `fidget_*` small idle motions) are optional. When the pack does not declare one, the app skips it or uses the fallback chain, so nothing is required.

### Limits for schema 2

| Limit | Value |
|-------|-------|
| Frame size | exactly 64 x 64 pixels (version 1: unchanged, 1 to 128) |
| Variants per action | 12 variants per action |
| Variant entries per pack | 64 |
| Variant weight | 1 to 100 |
| Unique frames in the pack | 384 frames |
| Declared decoded size (frame width x height x 4 x unique frames) | 24 MiB |
| `fps` for rest-class clips (`idle`, `sit`, `sleep`, `nap`, `fidget_*`) | at most 12 |
| Other limits | as in the Limits table above |

Frames are counted once per unique strip file, so two animations that share one PNG count once.

### What happens with mistakes

- A version 2 pack with a structural error is rejected as a whole and the built-in pet is used. Structural errors are wrong types, a weight outside 1 to 100, more than 12 variants for one action, more than 64 entries, a variant that names an animation you did not declare, a frame size other than 64 x 64, more than 384 frames or 24 MiB, or a rest-class clip above 12 fps.
- Unknown action keys and unknown emotion strings are ignored and logged without their text; the rest of the pack still loads. Spelling matters: `Sad` is not `sad`, so check the log if a mood never shows.
- Entries that are ignored still count towards the 64-entry total.

### How the app picks a look

For an action the app looks, in order, for: a variant that matches the current emotion; a `neutral` variant of the same action; the version 1 fallback chain from the table above; and finally nothing (the action is skipped) or `idle`. If the chosen variant's strip fails to decode at run time, the app falls back to the base animation of the same action (for example the plain `idle`), not to a still frame of `idle`.

### Optional clips for Living pet feel

The Living pet feel behaviour (see USAGE.md) uses these optional clips of a version 2 pack, all optional: `fidget_yawn` (the yawn after about a minute idle; falls back to `sit`, then `idle`), `fidget_stretch` (the stretch when the pet wakes; falls back to `idle`), `fidget_look` and `turn` (a glance toward the cursor; no clip, no glance; falls back to `idle`), `jump` (the pounce when a chase reaches the cursor; falls back to `happy`, then `idle`) and `happy` (greeting and pounce pose; falls back to `idle`). A missing clip never causes an error: the app falls back silently.

### Transparency and blending

Alpha must stay 0 or 255 in every pixel of every frame; there are no cross-fades and no soft edges. If you want a smooth change between two looks, draw it as a clip: an anticipation frame run before a jump, a landing clip, or a turn clip.

### Expressive animations setting

Players can switch the whole behaviour off with the **Expressive animations** checkbox in Settings (Appearance). With it off the pet behaves as before, and variants and the new clips are not used.


## Art originality

Only submit art you made yourself or have the right to use. Do not copy characters or sprites from other games or franchises.

## Example

`examples/example-pack` is a complete pack showing an optional `sleep` animation, a 4-frame walk and `facesLeft: true`.

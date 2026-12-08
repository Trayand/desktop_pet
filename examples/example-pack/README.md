# Example pack

A minimal pack for pack authors. Full guide: `docs/SKIN-PACKS.md`.

- `pack.json` declares 64x64 frames once, plus `fps` and `loop` per animation.
- `facesLeft` is `true` because the art is drawn facing left, so the app mirrors it when the pet walks right. Art facing right uses `false`.
- `idle.png`, `held.png` and `walk.png` are the required minimum set. `walk.png` is a 4-frame strip (256x64).
- `sleep.png` shows an optional animation with an open name; the app falls back to `idle` for names a pack does not declare.
- Alpha must be strictly 0 or 255.
- Try it by setting the `DESKTOPPET_PACK_DIR` environment variable to this folder and restarting the app.

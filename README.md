# Desktop Pet

A small animated cat that lives on your Windows desktop. It wanders, falls, lands on the taskbar and on the tops of your windows, follows your cursor, and can be picked up and thrown. Or, if you prefer, it can roam the whole desktop seen from above (Settings, **Where your pet walks**: Taskbar and windows, or Whole desktop). It never takes keyboard focus, never shows in the taskbar or Alt-Tab, and clicks on transparent pixels go to whatever is underneath. Custom skins are drop-in sprite packs.

Requires Windows 10 (build 17763) or later, 64-bit.

## Status

This is a first public version (0.1.0 is the planned number). Be aware of what has and has not been checked:

- The automated tests and scripted smoke checks pass on the developer PC.
- A clean-machine install and uninstall has not been tried: this is **unverified**.
- On-screen behaviour (how the pet looks and moves, the Settings window, the welcome window) has not been checked by a person: this is **unverified**.
- Releases are meant to be code-signed through SignPath Foundation. Until that application is approved, builds are unsigned.

## Install

1. Open the Releases page of this repository (`https://github.com/Trayand/desktop_pet/releases`).
2. Download `DesktopPet-win-Setup.exe` and run it. It installs just for you. There is no administrator prompt.
3. The installer adds a Start Menu shortcut only. There is no Desktop shortcut.

**SmartScreen.** Windows may show "Windows protected your PC". Choose **More info**, then **Run anyway**. A new program has no download history yet, and that warning fades as more people download it. Signing helps the program be identified, but does not remove the warning on day one.

Only one copy runs at a time. Starting a second copy does nothing.

## Start with Windows

Optional and off by default. When the switch is available, turning it on in Settings adds a per-user entry that starts the installed app after you sign in. It is removed when you uninstall. The switch is only available in an installed copy (it stays greyed out when you run from a build folder or the portable zip). The installed layout was checked with a scratch test, but a real sign-in launch has not been tried yet.

## Updates

Automatic updates are on by default. The app checks the release page on GitHub every few hours, downloads a new version quietly in the background, and installs it when you quit the app. It never restarts the app by itself. In Settings you can switch **Check for updates automatically** off, press **Check now**, and read the status line (for example "Last check failed (offline)"). Failures never show a pop-up.

See [PRIVACY.md](PRIVACY.md) for exactly what the update check sends.

## Uninstall

Open **Settings > Apps**, find Desktop Pet and choose Uninstall. This removes the program, the Start Menu shortcut, your settings (`settings.json`), your saved pet and needs (`state.json`), any `.bad` backup files, the logs, and the start-with-Windows entries.

**Your own skin packs are kept.** If `%APPDATA%\DesktopPet\skins` contains any packs you added, that folder stays. If it is empty, it is removed along with the data folder. Delete `%APPDATA%\DesktopPet` yourself if you want everything gone.

## Logs and bug reports

The app writes a small local log to `%APPDATA%\DesktopPet\logs`. In Settings, press **Open logs folder** to see it. Nothing is uploaded. Logs hold app events such as skin rejections and unexpected errors. Your Windows profile path is replaced by `%USERPROFILE%`, and window titles, icon names and typed text are never written.

To report a bug, open an issue on the repository and attach the newest log file. Look over it first; it is plain text. Native crashes (the whole process dying without a .NET error) are not logged, and no crash dump files are written.

## Using it

See [docs/USAGE.md](docs/USAGE.md) for the tray menu, Settings, the panic hotkey, and how the pet behaves. The pet can sometimes dodge a click and can react to the time of day, a low battery and (opt-in) newly opened windows; each is a switch in Settings, and the usage guide explains them. Custom skins are explained in [docs/SKIN-PACKS.md](docs/SKIN-PACKS.md).

Where your pet walks: **Taskbar and windows** (the default platformer: gravity, window tops, climbing, jumping) or **Whole desktop** (it wanders anywhere on the screen, walks over windows, and walks straight to the cursor, the bowl and the house). It applies live to every pet; see the "Where your pet walks" section of docs/USAGE.md. Whole desktop mode is verified by automated tests only and was not seen on screen.

React to how you work (on by default, under Expressive animations in Settings): a resting pet now and then walks over to peek at the window you are using, the pets get excited when you are busy and cheer when a busy stretch ends, one dozes while you read, and after about an hour without a break they yawn and stretch (no pop-ups). It only notices whether input happened and how long the same window has been in front, never titles, program names or what you type; see the "React to how you work" section of docs/USAGE.md. Verified by automated tests only, not seen on screen.

Pet types: the calico **cat** is the default; a golden **hamster**, a small shiba-like **dog**, a smiling leopard **gecko** and a cheeky white **goose** come with the app too. Pick one in Settings, **Skin** (**Cat (built-in)**, **Hamster (built-in)**, **Dog (built-in)**, **Gecko (built-in)**, **Goose (built-in)**), or per pet under Pets; see "Choosing a pet type" in docs/USAGE.md. The hamster, dog, gecko and goose were checked on rendered preview sheets and by automated tests, not yet on screen.

Multiple pets: you start with one pet. In Settings, under Pets, you can add more (the cap is shown there); they share one bowl and one house and may chase each other. This is verified by automated tests only and was not seen on screen. Details are in the Multiple pets section of docs/USAGE.md.

## Build from source

You need the .NET SDK pinned in `global.json` (.NET 10).

```
dotnet build DesktopPet.sln
dotnet test --project tests/DesktopPet.Core.Tests
dotnet test --project tests/DesktopPet.Platform.Windows.Tests
src\DesktopPet.App\bin\Debug\net10.0-windows10.0.17763.0\DesktopPet.exe
```

To make a local, **unsigned** installer, install the Velopack tool once (`dotnet tool install --global vpk --version 1.2.161`) and run `scripts\pack.ps1`. The result is in `artifacts\releases`. Releases for others are built by the workflow in `.github/workflows/release.yml`, which is written but has not been run yet; the steps the owner must do first are in [docs/RELEASE-CHECKLIST.md](docs/RELEASE-CHECKLIST.md).

## Security, privacy, licenses

- [SECURITY.md](SECURITY.md): how to report a problem privately, and what the app does and does not do.
- [PRIVACY.md](PRIVACY.md): what is stored, what is logged, and what the update check sends.
- [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md): licenses of the libraries used.
- [CHANGELOG.md](CHANGELOG.md): what changed.

## License

MIT. The `LICENSE` file is added by the repository owner.

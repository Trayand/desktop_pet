# Desktop Pet

<p align="center">
  <img src="docs/images/pets-lineup.png" alt="The five built-in pets side by side: a calico cat, a golden hamster, a shiba-like dog, a leopard gecko and a white goose" width="900">
</p>

<p align="center"><b>Little pixel pets that live on your Windows desktop: they walk on your taskbar and windows, nap in their house, and stay out of your way.</b></p>

<p align="center"><a href="https://github.com/Trayand/desktop_pet/releases/latest"><b>Download the latest release</b></a> · Windows 10 (build 17763) or later, 64-bit · free and open source (MIT)</p>

## What it does

- **Roams your desktop.** The pet wanders, falls, lands on the taskbar and on the tops of your windows, climbs, follows your cursor, and can be picked up and thrown. Or switch to **Whole desktop** and it roams the whole screen, seen from above.
- **Twenty-four pets.** A calico **cat** (the default), a golden **hamster**, a shiba-like **dog**, a smiling leopard **gecko**, a cheeky white **goose**, a **pig, elephant, turtle, duck, rabbit, frog, penguin and owl**, a **fox, red panda, panda, monkey and capybara**, and a **hedgehog, sheep, otter, axolotl, baby dragon and snake**, each with its own habits. Add more than one pet if you like.
- **Feeding and a house.** Click the bowl to feed your pet; click the house to send it to bed and see its sleeping head in the doorway.
- **Reacts to how you work.** It peeks at the window you are using, gets excited when you are busy, dozes while you read and yawns when you have gone an hour without a break. It never reads titles, program names or what you type.
- **Sounds.** Each pet has its own little synthesised voice (off by default).
- **Pets play together.** Two pets close to each other play tag, play-fight, groom each other or nap side by side.
- **Toys.** From the tray menu, throw a ball for the pets to race for and bring back, turn on a laser dot for them to chase, or give a treat.
- **Pranks, only if you ask.** Moving a desktop icon, carrying off the cursor or nudging a window are all off by default and each needs your confirmation.
- **Never in the way.** It never takes keyboard focus, never shows in the taskbar or Alt-Tab, and clicks on transparent pixels go to whatever is underneath. It hides during full-screen apps.
- **Custom skins.** Drop in your own sprite pack.

<p align="center">
  <img src="docs/images/scene.png" alt="Illustration of a desktop: the dog walks along the taskbar, the cat sits on top of a window, the gecko climbs the window's side, the goose pecks next to a full bowl and the hamster sleeps in its house" width="900">
</p>
<p align="center"><sub>Illustration built from the real pet frames; the window and taskbar are drawn shapes.</sub></p>

## Status

This is an early public version. Be aware of what has and has not been checked:

- The automated tests and scripted smoke checks pass on the developer PC.
- A clean-machine install and uninstall has not been tried: this is **unverified**.
- On-screen behaviour (how the pets look and move, the Settings window, the welcome window) has not been checked by a person: this is **unverified**. The newer features (Whole desktop, React to how you work, Pets play together, Toys, Multiple pets) are verified by automated tests only and were not seen on screen; the hamster, dog, gecko and goose were checked on rendered preview sheets and by automated tests.
- Releases are meant to be code-signed through SignPath Foundation. Until that application is approved, builds are unsigned.

## Install

1. Open the [latest release](https://github.com/Trayand/desktop_pet/releases/latest) (all versions: `https://github.com/Trayand/desktop_pet/releases`).
2. Download `DesktopPet-win-Setup.exe` and run it. It installs just for you; there is no administrator prompt.
3. The installer adds a Start Menu shortcut only, no Desktop shortcut.

**SmartScreen.** Windows may show "Windows protected your PC". Choose **More info**, then **Run anyway**. A new program has no download history yet, and the warning fades as more people download it. Signing helps identify the program but does not remove the warning on day one.

Only one copy runs at a time. Starting a second copy does nothing.

## Using it

See [docs/USAGE.md](docs/USAGE.md) for the tray menu, Settings, the panic hotkey and how the pets behave. Custom skins are explained in [docs/SKIN-PACKS.md](docs/SKIN-PACKS.md).

- **Where your pet walks** (Settings): **Taskbar and windows** (the default platformer: gravity, window tops, climbing, jumping) or **Whole desktop** (it wanders anywhere on the screen, walks over windows, sometimes rests on top of one, and walks straight to the cursor, the bowl and the house). It applies live to every pet.
- **Pet types:** pick one in Settings, **Skin** (**Cat (built-in)**, **Hamster (built-in)**, **Dog (built-in)**, **Gecko (built-in)**, **Goose (built-in)** and the eight newer ones), or per pet under Pets; see "Choosing a pet type" in the usage guide.
- **Multiple pets:** you start with one pet. In Settings, under Pets, you can add more (the cap is shown there); they share one bowl and one house and may chase each other. See the Multiple pets section of the usage guide.
- **Reactions:** the pet can sometimes dodge a click and can react to the time of day, a low battery and (opt-in) newly opened windows; each is a switch in Settings.
- **React to how you work** and **Pets play together** are on by default, under Expressive animations in Settings. React to how you work only notices whether input happened and how long the same window has been in front. With Pets play together on Calm, only the gentle games run.
- **Toys** (tray menu): **Throw a ball** (the pets race for it and bring it back toward your cursor), **Laser pointer** (a dot to chase for 60 seconds), **Give a treat** (3 an hour) and **Put toys away**. Toys hide during full-screen apps and pause, and the panic hotkey puts them away; see the "Toys" section of the usage guide.

## Start with Windows

Optional and off by default. When the switch is available, turning it on in Settings adds a per-user entry that starts the installed app after you sign in; it is removed when you uninstall. The switch is only available in an installed copy (it stays greyed out when you run from a build folder or the portable zip). The installed layout was checked with a scratch test, but a real sign-in launch has not been tried yet.

## Updates

Automatic updates are on by default. The app checks the release page on GitHub every few hours, downloads a new version quietly in the background, and installs it when you quit the app. It never restarts the app by itself; the tray menu offers **Restart to update** once a download is ready. In Settings you can switch **Check for updates automatically** off, press **Check now**, and read the status line (for example "Last check failed (offline)"). Failures never show a pop-up. See [PRIVACY.md](PRIVACY.md) for exactly what the update check sends.

## Uninstall

Open **Settings > Apps**, find Desktop Pet and choose Uninstall. This removes the program, the Start Menu shortcut, your settings (`settings.json`), your saved pet and needs (`state.json`), any `.bad` backup files, the logs, and the start-with-Windows entries.

**Your own skin packs are kept.** If `%APPDATA%\DesktopPet\skins` contains any packs you added, that folder stays; if it is empty, it is removed along with the data folder. Delete `%APPDATA%\DesktopPet` yourself if you want everything gone.

## Logs and bug reports

The app writes a small local log to `%APPDATA%\DesktopPet\logs`. In Settings, press **Open logs folder** to see it. Nothing is uploaded. Logs hold app events such as skin rejections and unexpected errors. Your Windows profile path is replaced by `%USERPROFILE%`, and window titles, icon names and typed text are never written.

To report a bug, [open an issue](https://github.com/Trayand/desktop_pet/issues/new/choose) and attach the newest log file. Look over it first; it is plain text. Native crashes (the whole process dying without a .NET error) are not logged, and no crash dump files are written. Security problems go through [SECURITY.md](SECURITY.md) instead.

## Build from source

You need the .NET SDK pinned in `global.json` (.NET 10).

```
dotnet build DesktopPet.sln
dotnet test --project tests/DesktopPet.Core.Tests
dotnet test --project tests/DesktopPet.Platform.Windows.Tests
src\DesktopPet.App\bin\Debug\net10.0-windows10.0.17763.0\DesktopPet.exe
```

To make a local, **unsigned** installer, install the Velopack tool once (`dotnet tool install --global vpk --version 1.2.161`) and run `scripts\pack.ps1`. The result is in `artifacts\releases`. Releases for others are built by the workflow in `.github/workflows/release.yml`, which is written but has not been run yet; the steps the owner must do first are in [docs/RELEASE-CHECKLIST.md](docs/RELEASE-CHECKLIST.md).

The README images are generated from the pet art: `dotnet run --project tools/DesktopPet.ArtGen -- --readme-art docs/images`.

## Security, privacy, licenses

- [SECURITY.md](SECURITY.md): how to report a problem privately, and what the app does and does not do.
- [PRIVACY.md](PRIVACY.md): what is stored, what is logged, and what the update check sends.
- [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md): licenses of the libraries used.
- [CHANGELOG.md](CHANGELOG.md): what changed.

## License

MIT. The `LICENSE` file is added by the repository owner.

# Privacy

Desktop Pet has no accounts, no telemetry and no analytics. It does not upload your files, your logs or anything about your computer.

## What is stored on your PC

All of it stays on your PC.

| What | Where |
|------|-------|
| Settings (`settings.json`) | `%APPDATA%\DesktopPet` |
| Pet position and needs (`state.json`) | `%APPDATA%\DesktopPet` |
| Your skin packs | `%APPDATA%\DesktopPet\skins` |
| Undo file for the icon and window pranks (`prank-journal.json`, only if you turn a prank on) | `%APPDATA%\DesktopPet` |
| Log files | `%APPDATA%\DesktopPet\logs` |
| Program files | `%LOCALAPPDATA%\DesktopPet` |
| Start with Windows (only if you turn it on) | a per-user entry in the Windows registry |

## What the logs contain

Logs hold app events: start and exit, skin packs that were rejected and why, update check results, and unexpected errors. Your Windows profile folder is replaced by `%USERPROFILE%` before anything is written. Window titles, icon names, file names on your desktop and typed text are never logged. The log is small (about 1 MB, plus one older copy) and is deleted on uninstall. The **Open logs folder** button in Settings opens it so you can read it before sharing it.

There are no crash dump files and no Windows Error Reporting dumps are configured by the app.

## Reactions

The pet can react to a few things on your PC. To do that, the app reads only these values, on your PC:

- the local clock (to know when it is morning or late evening);
- the battery percentage and whether AC power is connected (to notice a low battery);
- the number of windows opened or closed within a few seconds (only a count, and only if you switch **React to open windows** on; it is off by default).

For **React to how you work** the app also reads how long the same window has been in front and whether any input happened in each second (from the same last-input timestamp it already reads), to time the pet's reactions; nothing new is stored or logged.

The app never reads window titles, program names or notification text, and it does not read the contents of your notifications at all. It only checks whether Windows is in a quiet state (such as quiet time, a presentation or a full-screen app) so that the pet can stay silent. None of these values is stored or logged. The log may hold fixed words such as the fact that a reaction happened, and nothing else about it. Nothing is sent anywhere; everything stays on your PC. Each reaction has its own switch in Settings. The statement above that window titles are never logged stays true.

## Sound check

To explain why you hear nothing, the Settings window reads the name of your default output device, and whether that device or the app's entry in the Windows volume mixer is muted or at zero. The name is shown in Settings only. It is never stored or logged.

## Update check

If **Check for updates automatically** is on (the default), the app contacts the release page of this project on GitHub over HTTPS every few hours. GitHub, like any web server, sees the IP address making the request. Nothing else about you or your computer is sent by the app: no identifier, no list of programs, no usage data. GitHub's own privacy statement applies to what GitHub does with the request.

To stop all update checks, switch **Check for updates automatically** off in Settings. No request is made while it is off.

## Code signing

Releases are meant to be signed through SignPath Foundation. No information is transferred from the app to SignPath. Only the release program files are signed, in the project's build pipeline, before you download them. (Draft wording, to be confirmed by the repository owner when the SignPath application is approved.)

## Your skins

Skin packs you add stay in your skins folder. Uninstalling the app keeps them (if the folder contains any packs). Delete `%APPDATA%\DesktopPet` to remove everything.

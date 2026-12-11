# Security Policy

## Supported versions

Only the latest release is supported. Please update before reporting.

## Reporting a vulnerability

Please report privately. Do not open a public issue for a security problem.

Use GitHub private vulnerability reporting on this repository: open the Security tab and choose "Report a vulnerability". This is the only reporting channel.

Include the version, what you did, and what happened. You can expect an acknowledgement, but this is a small hobby project and no response time is promised.

## What the app does

- Installs per user. No administrator rights and no UAC prompt.
- Writes only to its own install folder (`%LOCALAPPDATA%\DesktopPet`), its data folder (`%APPDATA%\DesktopPet`), and per-user registry values under `HKEY_CURRENT_USER` (the optional start-with-Windows entry).
- Checks for updates only from one fixed HTTPS GitHub release page chosen at build time. There is no setting or file that changes that address in a normal build.
- Releases are meant to be code-signed through SignPath Foundation once that application is approved. Until then builds are unsigned.
- Sends no telemetry and has no accounts. See [PRIVACY.md](PRIVACY.md).
- Desktop effects on other programs (moving icons, grabbing the cursor, nudging windows) are off by default. Each one runs only after you turn it on in Settings and confirm a consent window. They stop and undo on the panic hotkey, Pause, fullscreen, lock and disconnect, and are refused in a remote session or when an administrator window is in front. They were tested with fakes only and have not been checked on a real PC.

## What the app does not do

- It does not run with elevated rights, and does not install a service or driver.
- It does not read window titles, icon names or typed text, and does not log them.
- It does not upload logs or crash information.

## Known limits

- Native crashes (the process dying without a .NET error) are not logged, and no crash dump files are written.
- Downloaded update files are checked by the update library (size and hash from the release feed). A separate Windows signature check of the downloaded program (WinVerifyTrust) is not done in this version.
- Variables starting with `DESKTOPPET_` are developer switches. They are not meant for users and are not a supported way to configure the app. The update source override exists only in Debug builds.
- Restoring after a crash trusts a small undo file in your data folder, which a program running as you could edit.
- A clean-machine install and uninstall has not been verified by the owner.

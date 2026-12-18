# ADR 0016: Restart to update in Settings

Status: accepted (0.4.4)

## Context
An update is downloaded quietly and installed when the app quits. The only way to restart into it was the tray menu item "Restart to update", which many users never find. Settings, General, Updates has a Check now button but no way to finish the update.

## Decision
Settings, General, Updates gets a **Restart to update** button. It is visible only while an update is downloaded and waiting. It uses the same path as the tray item: quit, install the update, start the app again.

## Consequences
After Check now finds and downloads an update, the user can finish it in one click instead of quitting and starting over. Nothing changes for users who ignore it: the update still installs on the next quit.

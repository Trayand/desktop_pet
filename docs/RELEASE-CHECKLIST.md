# Release Checklist (owner only)

The release pipeline (`.github/workflows/ci.yml`, `.github/workflows/release.yml`) was written but has **never been run**. Nothing has been signed, uploaded or published. Every step below needs the owner: an account, an approval, or a decision. Do them in order.

1. **Add the LICENSE file.** The documents say MIT. Add `LICENSE` (MIT text) yourself. The pipeline never creates it.
2. **Keep private files out of the public repository.** The public repository is exported from a private working copy; private planning notes and maintainer logs are not part of it. The README, CI and release workflow do not need them.
3. **Placeholders (done).** The repository address is filled in, including the update URL constant in `src/DesktopPet.App/VelopackUpdateSource.cs`, so the app checks for updates and Settings no longer says "Updates are not configured in this build" (the guard tests for that file derive from `IsConfigured`). Security reports go only through GitHub private vulnerability reporting (see SECURITY.md); make sure it is switched on in the repository settings once the repository is public.
4. **Confirm the built-in art.** Confirm where the built-in cat art came from and that you may ship it under MIT. Only you can confirm this.
5. **Apply to SignPath Foundation.** Apply for the free open-source signing certificate. Publish the code signing policy page, including the text "Free code signing provided by SignPath.io, certificate by SignPath Foundation". The action input names were checked against the action's `action.yml` at the pinned commit (2026-12-11), and each signing step now waits up to an hour for your approval. The slugs are still yours to create: project `desktop-pet`, signing policy `release-signing`, and artifact configurations `publish` (the program folder) and `installer` (Setup.exe and the Portable zip contents).
6. **Set up the GitHub Environment.** Create the Environment `release-signing` with required reviewers, and add the secret `SIGNPATH_API_TOKEN` to it. Add the repository variable `SIGNPATH_ORG_ID`. Until that variable exists the signing job in `release.yml` is skipped rather than failed, so a tag push shows only the build-and-test job.
7. **Pin action versions.** Replace every `<FULL_SHA_TODO>` in both workflows with the full 40-character commit SHA of that action (keep the version in the trailing comment). `scripts\verify-release-workflow.ps1` reports the count of unpinned actions as a known warning until this is done.
8. **Resolve the two red smokes.** `scripts\phase5-smoke.ps1` and `scripts\fullscreen-smoke.ps1` must pass. Run them with no maximized window in front. If one stays red, you may accept the known red **in writing**; never loosen the assertion.
9. **Check the signing order.** The release workflow signs in two stages (program files before packing, then the installer after packing). The installer layout after signing was only checked statically, not at runtime. Run `scripts\verify-release-workflow.ps1` to confirm `release.yml` still has that order; it reads the maintainer's spike record when present and skips that one check when it is not.
10. **Confirm the version.** The first public version is 0.1.0. The tag must **not** be `v1.0.0` or higher until you have explicitly accepted 1.0.0 in writing.
11. **Tag `v0.1.0` and push it.** The tag drives everything: publish `-p:Version`, `vpk -v`, and a check that the published exe's version equals the tag. Pushing the tag is the only thing that starts the pipeline.
12. **Approve the two SignPath requests.** Approve the signing request for the program files, then the one for `Setup.exe` and the Portable zip contents (root `DesktopPet.exe`, `Update.exe`).
13. **Review the draft release.** The pipeline uploads a **draft** only, after `scripts\verify-signatures.ps1 -RequireTimestamp` passes. Check the files, the release notes and the THIRD-PARTY-NOTICES.md produced by the run.
14. **Run VirusTotal (owner-only upload).** Upload `Setup.exe`, `DesktopPet.exe` and `Update.exe` yourself. Pass criteria: no "malicious" or "trojan" verdict, and at most 2 generic or heuristic hits, which you list in the release notes. Do not upload from CI.
15. **Install the signed `Setup.exe` once.** The signing order could only be checked statically, so run the signed `Setup.exe` once on a machine of your choice before publishing, confirm it installs and starts, and uninstall it. If you decline, the first-install behaviour of the signed installer stays **unverified**.
16. **Publish the draft** from the GitHub Releases page.
17. **Run the 24-hour soak.** `scripts\soak-idle.ps1 -Hours 24` on a normal desktop session. Record CPU, memory, and GDI and USER object counts.

## Unsigned beta (until signing is approved)

`.github/workflows/beta-unsigned.yml` is started by hand (Actions, "Beta (unsigned)", "Run workflow", version such as `0.1.0`). It builds, runs the tests, packs without signing and uploads a **draft** release; it never publishes. Before publishing the draft: install its `Setup.exe` once, and keep the release notes' warning that Windows SmartScreen shows "Windows protected your PC" for unsigned files ("More info", then "Run anyway"). Publish it as a normal release, not a pre-release: the app only looks for updates in normal releases. After SignPath is approved, use the signed pipeline above with the next version number.

## Not part of this release

- Microsoft Store and MSIX packaging are deferred until after version 1.
- A clean-machine install and uninstall stays **unverified** unless you supply a machine.
- The staged Windows signature check of downloaded updates, native crash dumps and Windows Error Reporting dumps are not done in this version.

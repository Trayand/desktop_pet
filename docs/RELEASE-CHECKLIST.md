# Release Checklist (owner only)

The release pipeline (`.github/workflows/ci.yml`, `.github/workflows/release.yml`) was written but has **never been run**. Nothing has been signed, uploaded or published. Every step below needs the owner: an account, an approval, or a decision. Do them in order.

1. **Add the LICENSE file.** The documents say MIT. Add `LICENSE` (MIT text) yourself. The pipeline never creates it.
2. **Keep private files out of any public repository.** Exclude the `.planning/` folder and `manual-check.md` (planning notes and the manual-check log). The README, CI and release workflow do not need them.
3. **Fill in the placeholders.** Replace `TODO_OWNER` and `TODO_REPO` in the README, SECURITY.md (also `TODO_OWNER_CONTACT`) and, most importantly, the update URL constant in `src/DesktopPet.App/VelopackUpdateSource.cs`. Until that constant is replaced, the app makes no update request and Settings says updates are not configured. After replacing it, run the guard test written for that file in plan 08-06 and confirm Settings no longer says "Updates are not configured in this build" (the guard derives from `IsConfigured`).
4. **Confirm the built-in art.** Confirm where the built-in cat art came from and that you may ship it under MIT (art provenance, D-13). Only you can confirm this.
5. **Apply to SignPath Foundation.** Apply for the free open-source signing certificate. Publish the code signing policy page, including the text "Free code signing provided by SignPath.io, certificate by SignPath Foundation". The workflow's SignPath inputs (project and policy slugs, artifact configuration names, action input names) are **assumed**; check them against SignPath's own documentation and the action's `action.yml`, and create matching artifact configurations for the publish folder and the installer files.
6. **Set up the GitHub Environment.** Create the Environment `release-signing` with required reviewers, and add the secret `SIGNPATH_API_TOKEN` to it. Add the repository variable `SIGNPATH_ORG_ID`.
7. **Pin action versions.** Replace every `<FULL_SHA_TODO>` in both workflows with the full 40-character commit SHA of that action (keep the version in the trailing comment). `scripts\verify-release-workflow.ps1` reports the count of unpinned actions as a known warning until this is done (D-25).
8. **Resolve the two red smokes.** `scripts\phase5-smoke.ps1` and `scripts\fullscreen-smoke.ps1` must pass (D-12). Run them with no maximized window in front. If one stays red, you may accept the known red **in writing**; never loosen the assertion.
9. **Check the signing-order spike result.** Read `.planning/phases/08-distribution-release-hardening/08-SIGN-SPIKE.md` (the 08-SIGN-SPIKE.md result: `SIGNING_ORDER: two-stage`, static check only, runtime not proven) and confirm `release.yml` still matches it by running `scripts\verify-release-workflow.ps1`. If you keep a copy of the spike result elsewhere, update the path used by the script.
10. **Confirm the version.** The first public version is 0.1.0. The tag must **not** be `v1.0.0` or higher until you have explicitly accepted 1.0.0 in writing (D-07).
11. **Tag `v0.1.0` and push it.** The tag drives everything: publish `-p:Version`, `vpk -v`, and a check that the published exe's version equals the tag. Pushing the tag is the only thing that starts the pipeline.
12. **Approve the two SignPath requests.** Approve the signing request for the program files, then the one for `Setup.exe` and the Portable zip contents (root `DesktopPet.exe`, `Update.exe`).
13. **Review the draft release.** The pipeline uploads a **draft** only, after `scripts\verify-signatures.ps1 -RequireTimestamp` passes. Check the files, the release notes and the THIRD-PARTY-NOTICES.md produced by the run.
14. **Run VirusTotal (owner-only upload).** Upload `Setup.exe`, `DesktopPet.exe` and `Update.exe` yourself. Pass criteria (D-10): no "malicious" or "trojan" verdict, and at most 2 generic or heuristic hits, which you list in the release notes. Do not upload from CI.
15. **Install the signed `Setup.exe` once (MC-119).** The signing-order spike could only check the signed installer's layout statically, so run the signed `Setup.exe` once on a machine of your choice before publishing, confirm it installs and starts, and uninstall it. If you decline, the first-install behaviour of the signed installer stays **unverified**.
16. **Publish the draft** from the GitHub Releases page.
17. **Run the 24-hour soak (MC-130).** `scripts\soak-idle.ps1 -Hours 24` on a normal desktop session. Record CPU, memory, and GDI and USER object counts.

## Not part of this release

- Microsoft Store and MSIX packaging are deferred until after version 1 (D-11).
- DIST-01 clean-machine install and uninstall proof stays **UNVERIFIED** unless you supply a machine.
- The staged Windows signature check of downloaded updates, native crash dumps and Windows Error Reporting dumps are not done in this version.

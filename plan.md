# rattlepop release ledger

Last updated: 2026-08-11
Local development version: 3.4.2
Public release status: Lemon Squeezy approved; blocked on live configuration and release verification

This file contains current decisions, blockers, and release checks. Completed implementation history remains available in Git.

## Current blockers

- Configure the approved Lemon Squeezy store with live monthly, yearly, and lifetime products or variants, then replace the five zero provider IDs with verified live values.
- Obtain professional review of the EULA, privacy policy, refund policy, public seller identity, student verification, and lifetime-update wording.
- Complete a real purchase, activation, validation, refund or revocation, deactivation, and update-entitlement test.
- Build the publishable installer without `-AllowUnconfiguredLicensing`.
- Test fresh install, upgrade, and uninstall on clean Windows 10 and Windows 11 systems.
- Test migration from the historical ClickOnce 2.12.1 package.
- Publish the installer and `version.json` only after all release gates pass.

## Locked product decisions

- rattlepop is proprietary, closed-source, and published by `Jamir-boop`.
- Lemon Squeezy is the first payment and licensing provider. Do not maintain two providers at once.
- Prices are `$2/month`, `$9.99/year`, and `$15` lifetime.
- The launch lifetime price is `$10` for 30 calendar days.
- Verified students can receive an individual `$8` lifetime offer.
- The full trial is 14 calendar days and requires no card or email.
- Each paid license allows three activation instances.
- Paid entitlement refresh starts after day 10, warns once after day 20, and gates after day 30 without successful validation.
- Definitive invalid, expired, disabled, refunded, wrong-product, or wrong-variant responses gate immediately without deleting the saved key.
- Update downloads require entitlement validation when due.
- Updates are check-and-notify only. The app does not download or install updates automatically.
- Initial installers are unsigned and per-user, with no UAC requirement.
- Standard, Standard Black, Adwaita, and Adwaita Yellow are product-owned cursor collections. Standard is the fresh-install default.
- The application has no analytics or telemetry SDK.
- The public site is `rattlepop.click`; support is `support@rattlepop.click`.
- Checkout, installer downloads, `version.json`, and Meta Pixel stay gated until release checks pass.

## Completed foundation

- Proprietary license and MouseKeyHook third-party notice are present.
- Trial, activation, validation, deactivation, update entitlement, and local DPAPI state are implemented.
- All activation gestures share one license gate.
- Settings includes license, cursor, trigger, advanced, and about sections.
- The updater uses a fixed HTTPS manifest and fixed download page.
- The NSIS installer is per-user and preserves application data by default.
- Upgrade shutdown waits for real executable write access.
- Four bundled collections contain all 14 roles and calibrated hotspot manifests.
- The public website, legal pages, support pages, and real product demonstration are live.
- Lemon Squeezy approved the live store on 2026-08-10; `shop.rattlepop.click` responds over HTTPS.
- Cursor activation latency, cursor restoration, hotspot calibration, and installer executable-lock handling were improved in versions 3.2.1 through 3.2.3.
- The Signal Rail settings redesign shipped in the 3.3.0 development line.
- Debug and Release builds, cursor-resource validation, and upgrade smoke checks exist in `smoke-test.ps1`.

## Review findings — resolved 2026-08-11

### Corrective work

- [x] Bundled setup now copies calibrated hotspot settings only when the user file does not exist. The destructive one-time reset and setting were removed.
- [x] The settings window minimum is `800 x 480`, constrains its dimensions to the current Windows work area, and enables horizontal scrolling when necessary.
- [x] Cursor, trigger, hotkey, license-key, collection, and cursor-position inputs have explicit WPF automation names.
- [x] The release-gated download page now reports 3.3.5, store approval, and the real remaining production-licensing checks. The corrected page is live.

### Maintainability follow-up

- `SettingsWindow.xaml.cs` is now more than 2,200 lines. Do not add another settings feature to this file. Extract only the next feature area that must change; do not start a broad rewrite before release.
- Keep the checked-in Impeccable tooling if it remains part of the project workflow, but prune obsolete generated mock and review images before the public-release tag. They add about 28 MiB and do not ship in the installer.

## Planned feature — Laser pointer (3.4.0)

### Confirmed behavior

- Laser mode starts Off after every launch. The tray command directly below Settings is always available and shows the armed state with its check mark and tooltip.
- The Triggers page contains one Signal Rail panel with a live On/Off switch, optional shortcut recorder, Clear action, and `Not assigned` default.
- The assigned shortcut toggles only on its rising edge. `Esc` turns laser mode Off. Shortcut, `Esc`, click, and drag input always pass through to Windows and the application underneath.
- Left-drag draws while the underlying application still receives the drag. Right and middle buttons are unchanged. Shake and cursor enlargement can remain active at the same time.
- The existing license gate controls Off-to-On changes. License denial leaves the mode Off and opens the current license prompt.
- Native WPF overlays render a fixed red, maximum 4-DIP trail with 0.6 point smoothing, a 50-sample taper, and quartic one-second expiry. Single points are invisible and separate strokes fade independently.
- One click-through overlay is reused per monitor. It clips at monitor edges, converts global physical coordinates for each monitor DPI, and is visible only while a trail draws or fades.
- Trails clear on mode exit, session or desktop change, display reconfiguration, license loss, and application exit. The render timer stops when no trail remains.
- Version 1 has no configurable color, width, fade duration, collaboration, saved active state, Windows-key shortcut, or cursor badge. No Excalidraw code, asset, package, or new runtime dependency is included.

### Implementation checklist

- [x] Extract existing trigger fields and handlers into `SettingsWindow.Triggers.cs` without a new settings framework.
- [x] Add the Triggers panel, tray command, shared runtime state, license gate, tooltip, and settings synchronization.
- [x] Add `LaserHotkeyModifiers` and `LaserHotkeyKey` with reset and backward-compatible package import/export behavior.
- [x] Extend the existing global hook with pass-through mouse down/up, shortcut toggle, and cancel notifications.
- [x] Add active-only per-monitor WPF trail overlays and the focused debug self-check.
- [x] Bump assembly, file, and informational versions to 3.4.0. Leave the public website unchanged.

### 3.4.0 verification gates

- [x] Debug build completed with zero warnings and zero errors.
- [x] `./smoke-test.ps1`
- [x] `./build.ps1 -Configuration Release -SkipInstaller`
- [ ] Verify tray, settings switch, shortcut, `Esc`, restart-Off, reset, and package round-trip synchronization.
- [ ] Verify pass-through text selection or object dragging and unchanged right and middle buttons.
- [ ] Verify same-screen and cross-monitor trails at 100%, 125%, 150%, mixed DPI, and negative virtual coordinates.
- [ ] Verify concurrent shake/enlargement, license denial or loss, session change, display change, and exit cleanup.
- [x] Confirm layered windows and the render timer are inactive after the final fade. The controlled Release probe confirmed both states and recorded the active load below.
- [x] Build the local 3.4.0 installer with `./build.ps1 -AllowUnconfiguredLicensing`.
- [x] Test a fresh install and upgrade from 3.3.5 while rattlepop is running. The local installer remains unpublished.

### 3.4.0 performance review — 2026-08-11

- Test system: Release build, Intel Core i5-1235U, 12 logical processors, one 1920×1080 monitor at 100% DPI.
- The real app used 0 ms process CPU over a 10-second idle sample. Working set, private memory, handles, and thread count remained stable.
- Four controlled runs of the real laser renderer used 2.05–2.41 CPU-seconds per five seconds of active drawing, equal to about 41–48% of one logical processor. Each run added about 3.4–4.0 MiB of temporary private memory and caused one generation-0 collection.
- The 1.2-second fade used 0.31–0.38 CPU-seconds. The layered window hid, its render timer stopped, and post-fade CPU returned to 0 ms over three seconds.
- The input-only control remained at 63–64 samples per second with negligible CPU. Active rendering increased dispatcher p95 intervals from 16–19 ms to 22–30 ms; maximum intervals remained about 31 ms.
- Static review found one new frozen `Pen` per visible segment per frame and duplicated trail state, timers, width calculations, and drawing work in every monitor window. These costs scale with active refresh rate and monitor count.
- [ ] Capture a privileged WPR/ETW CPU stack trace before performance changes. The current session could not enable the system-performance profiling policy, so the measured CPU cannot yet be divided reliably between WPF software rendering, segment allocation, and desktop composition.
- [ ] Repeat active measurements on real 125%, 150%, mixed-DPI, negative-coordinate, and multi-monitor hardware before publication.

### 3.4.1 laser performance corrections — 2026-08-11

- [x] Replace the per-monitor trail models and render timers with one global-physical trail state, one 16 ms render clock, and one frame segment buffer.
- [x] Keep one click-through window per monitor, but show and invalidate only windows intersected by a visible segment. Preserve mixed-DPI conversion and monitor-edge clipping.
- [x] Replace per-segment, per-frame `Pen` allocation with a fixed cache of 64 frozen red round pens from 1/16 DIP through 4 DIP.
- [x] Stop the render timer whenever no drawable segment exists, including an active one-point stroke. Restart it when a later move creates a segment.
- [x] Reject laser shortcut matches while either Windows key is held, including the release-Win-while-core-held edge case.
- [x] Queue hook-originated shortcut and `Esc` state changes onto the WPF dispatcher before licensing or UI work.
- [x] Extend the Debug self-check for smoothing, 50-sample tapering, quartic expiry, independent strokes, timer lifecycle, pen-cache bounds, monitor intersection, negative coordinates, DPI edge expansion, Windows-key rejection, rising-edge toggling, and `Esc` cancellation.
- [x] Debug build, Debug startup self-check, `./smoke-test.ps1`, and `./build.ps1 -Configuration Release -SkipInstaller` completed with zero warnings and zero errors.
- [x] Three controlled 1920×1080 Release runs used 0.56–0.69 CPU-seconds per five seconds, a 66–77% reduction from the 3.4.0 review range. Temporary private growth was 0.63–0.82 MiB with zero generation-0 collections. Active dispatcher p95 was 30.8–30.9 ms against a 30.8 ms control on this timer-resolution-limited probe. Fade CPU was 0.08–0.11 seconds; the timer and window stopped after fade; idle CPU returned to 0 ms.
- [ ] Verify pass-through, tray and settings synchronization, shortcut and `Esc`, concurrent enlargement, and license behavior in the installed app.
- [ ] Verify cross-monitor rendering on real 100%, 125%, 150%, mixed-DPI, and negative-coordinate monitor layouts.
- [x] Build the local 3.4.1 installer with `./build.ps1 -AllowUnconfiguredLicensing`. A silent upgrade from the running installed 3.4.0 app exited with code 0, stopped the old process, installed version 3.4.1, and produced an installed executable hash matching the Release build. The installer remains unpublished.

### 3.4.2 laser hot-path corrections — 2026-08-11

- [x] Defer laser trail state and full-monitor layered windows until the first successful laser activation. A focused one-monitor runtime check found zero laser layered windows before activation and exactly one new layered window after activation.
- [x] Parse normal and laser shortcuts only at detector startup or when shortcut settings change. Global keyboard hook events now reuse the parsed keys and modifier sets.
- [x] Replace the two per-segment quartic `Math.Pow` calls with multiplication while preserving the same easing curve.
- [x] Skip dispatcher work when `Esc` is received while laser mode is already inactive.
- [x] Debug build and `./smoke-test.ps1` completed with zero warnings and zero errors.
- [x] Build the local 3.4.2 installer with `./build.ps1 -AllowUnconfiguredLicensing`. The installer remains unpublished because licensing is unconfigured.

### Verification completed during review

- [x] `./smoke-test.ps1`
- [x] `./build.ps1 -Configuration Release -SkipInstaller`
- [x] `./website/deploy.ps1 -ValidateOnly`
- [x] Debug and Release builds completed with zero warnings and zero errors.
- [x] No committed provider secret or API key was found.
- [x] Local unconfigured 3.3.5 installer build; normal publish build correctly refused zero live IDs.
- [ ] Install and upgrade-test the local 3.3.5 installer.
- [ ] Manual high-DPI, keyboard, Narrator, activation-celebration, and cursor-latency checks.

## Release checklist

### Provider and legal

- [x] Confirm live store approval.
- [ ] Confirm the approved live payout currency, bank destination, schedule, minimum, and account-specific fees.
- [ ] Record verified live IDs in `LicenseService.cs`.
- [ ] Configure all three paid variants, launch discount, receipt, and post-purchase redirect.
- [ ] Complete professional legal review.
- [ ] Verify student-proof deletion and support procedures.

### Licensing and updates

- [ ] Verify fresh trial, expiry, clock rollback resistance, and restart persistence.
- [ ] Verify three successful activations and a clear fourth-device failure.
- [ ] Verify offline day-10, day-20, and day-30 behavior.
- [ ] Verify refund or revocation gates activation and update download.
- [ ] Verify deactivation releases a seat.
- [ ] Verify newer, equal, older, malformed, unavailable, and offline update manifests.

### Installer

- [ ] Verify clean Windows 10 installation.
- [ ] Verify clean Windows 11 installation.
- [ ] Verify upgrade preserves settings, license state, and custom collections.
- [ ] Verify historical ClickOnce migration.
- [ ] Verify online and offline uninstall behavior.
- [ ] Audit the final payload and checksum.

### Website and checkout

- [x] Replace the stale release-gate copy and deploy the corrected public pages.
- [ ] Enable live checkout links only after live product configuration and provider-ID verification.
- [ ] Publish the verified installer and `version.json`.
- [ ] Complete one live low-value purchase.
- [ ] Confirm exactly one Purchase event after hosted checkout.
- [ ] Verify download, policy, support, and receipt links.

### Beta and launch

- [ ] Run a private beta with five to ten Windows users.
- [ ] Observe install, SmartScreen, first run, trial, activation, and cursor discovery without coaching.
- [ ] Fix release-blocking defects and repeat affected checks.
- [ ] Launch organically before paid promotion.
- [ ] Keep the first Meta test at `$10/day` with a hard `$100` cap and stop after `$50` without a purchase.

## Release command sequence

1. Update assembly version and release notes once.
2. Run `./smoke-test.ps1`.
3. Run `./build.ps1` without `-AllowUnconfiguredLicensing`.
4. Test the installer matrix and inspect the payload.
5. Verify the SHA-256 checksum.
6. Upload the versioned installer, stable installer, checksum, and `version.json`.
7. Verify the live download and update-entitlement flow from a clean system.

## Operating constraints

- Never publish an installer built with `-AllowUnconfiguredLicensing`.
- Never compile test provider IDs into a production build.
- Never log complete license keys, customer email, or sensitive provider response bodies.
- Preserve `%APPDATA%` cursor collections and `%LOCALAPPDATA%` license state during normal upgrades.
- Treat unsigned SmartScreen warnings as a release risk until measured evidence justifies code-signing cost.

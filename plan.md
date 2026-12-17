# rattlepop release ledger

Last updated: 2026-10-14
Local development version: 3.5.1
Public release status: 3.5.1 is live at `rattlepop.click`. The manifest and both updater download routes match the tested installer.

This file contains current decisions, blockers, and release checks. Completed implementation history remains available in Git.

## Automated Windows acceptance — 3.5.1

- [x] Build Debug and the configured Release installer with Visual Studio Build Tools and NSIS on workLP (Windows 10 Enterprise LTSC, build 19044).
- [x] Pass 224 assertions in 19 Windows regression groups, including cold cursor decoding, 72-DPI rendering, WPF controls, native input hooks, settings persistence, license rollback, and a stalled TCP response on .NET Framework.
- [x] Pass all 14 pipeline checks in `run-c7fee93d146d`, including the complete `smoke-test.ps1`, silent install, 3.4.4-to-3.5.1 upgrade, settings/data retention, uninstall, recovery mutex exclusion, and reentrant restoration. The summary records `passed=true` and `restored=true`.
- [x] Restore the existing installation records, shortcuts, and user data. Remove the temporary scheduled task and retain the test logs and screenshots.
- [x] Collect the tested installer and its SHA-256 metadata in local `dist/`. This does not publish a release.
- [x] Publish 3.5.1 through Cloudflare Pages deployment `a92339b5`. Verify the live manifest, stable download, version-query download used by 3.4.4, versioned download used by 3.5.1, and checksum file. Both updater routes also pass a .NET Framework download check on workLP with SHA-256 `654768531e582a55cefc367369367a0371b3e337044b1ffeec6b191d7b71c012`. The user still needs to test the installed updater's download and Install flow.

The repeatable entry point is `tools/test-windows.py`. Windows 11, physical multi-monitor configurations, and the secure desktop remain outside this run's coverage.

## Post-launch priorities

- Obtain professional review of the EULA, privacy policy, refund policy, public seller identity, student verification, and lifetime-update wording.
- Monitor the first genuine customer purchase, activation, and update entitlement. Do not self-purchase with real card details; Lemon Squeezy warns that live payment testing can be treated as fraudulent.
- Test fresh install, upgrade, and uninstall on clean Windows 10 and Windows 11 systems.
- Test migration from the historical ClickOnce 2.12.1 package.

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
- A detected update opens one small non-modal window and downloads a checksum-verified installer in the background. Installation starts only after the user selects Install; canceled and completed downloads are removed.
- Initial installers are unsigned and per-user, with no UAC requirement.
- Standard, Standard Black, Adwaita, and Adwaita Yellow are product-owned cursor collections. Standard is the fresh-install default.
- The application has no analytics or telemetry SDK.
- The public site is `rattlepop.click`; support is `support@rattlepop.click`.
- Checkout, installer downloads, and `version.json` are live. Meta Pixel stays disabled until a production Pixel ID and consent-based campaign are ready.

## Completed foundation

- Proprietary license and MouseKeyHook third-party notice are present.
- Trial, activation, validation, deactivation, update entitlement, and local DPAPI state are implemented.
- All activation gestures share one license gate.
- Settings includes license, cursor, trigger, advanced, and about sections.
- The updater uses a fixed HTTPS manifest URL and a version-specific installer filename on the fixed download host. It requires the published SHA-256 and does not accept download URLs from the manifest.
- The NSIS installer is per-user and preserves application data by default.
- Upgrade shutdown waits for real executable write access.
- Four bundled collections contain all 14 roles and calibrated hotspot manifests.
- The public website, legal pages, support pages, and real product demonstration are live.
- Lemon Squeezy approved the live store on 2026-08-10; `shop.rattlepop.click` responds over HTTPS.
- Cursor activation latency, cursor restoration, hotspot calibration, and installer executable-lock handling were improved in versions 3.2.1 through 3.2.3.
- The Signal Rail settings redesign shipped in the 3.3.0 development line.
- Laser pointer mode, its licensed activation gate, Hold/Toggle shortcut, pass-through drawing, multi-monitor overlays, and focused self-checks are implemented in the 3.4.0 through 3.4.4 development line.
- The public home page presents cursor enlargement and Laser pointer product proof, with live checkout and installer downloads.
- Debug and Release builds, cursor-resource validation, and upgrade smoke checks exist in `smoke-test.ps1`.

## Review findings — resolved 2026-08-11

### Corrective work

- [x] Bundled setup now copies calibrated hotspot settings only when the user file does not exist. The destructive one-time reset and setting were removed.
- [x] The settings window minimum is `800 x 480`, constrains its dimensions to the current Windows work area, and enables horizontal scrolling when necessary.
- [x] Cursor, trigger, hotkey, license-key, collection, and cursor-position inputs have explicit WPF automation names.
- [x] The release-gated download page reports store approval and the real remaining production-licensing checks. Its stale version label is tracked as a current blocker.

### Maintainability follow-up

- `SettingsWindow.xaml.cs` is 1,832 lines after trigger logic moved to the focused 581-line `SettingsWindow.Triggers.cs` partial. Continue extracting only a feature area that must change; do not start a broad rewrite before release.
- Keep the checked-in Impeccable tooling if it remains part of the project workflow, but prune obsolete generated mock and review images before the public-release tag. They add about 28 MiB and do not ship in the installer.

## Implemented feature — Laser pointer (3.4.0 through 3.4.4)

### Confirmed behavior

- Laser mode starts Off after every launch. The tray command directly below Settings is always available and shows the armed state with its check mark and tooltip.
- The Triggers page contains one Signal Rail panel with a live On/Off switch, Hold/Toggle shortcut mode, optional shortcut recorder, Clear action, and `Not assigned` default.
- Toggle switches only on the shortcut rising edge. Hold keeps Laser active only while the shortcut matches. `Esc` turns laser mode Off. Shortcut, `Esc`, click, and drag input always pass through to Windows and the application underneath.
- Left-drag draws while the underlying application still receives the drag. Right and middle buttons are unchanged. Shake and cursor enlargement can remain active at the same time.
- The existing license gate controls Off-to-On changes. License denial leaves the mode Off and opens the current license prompt.
- Native WPF overlays render a fixed red, maximum 4-DIP trail with 0.6 point smoothing, a 50-sample taper, and quartic one-second expiry. Single points are invisible and separate strokes fade independently.
- One click-through overlay is reused per monitor. It clips at monitor edges, converts global physical coordinates for each monitor DPI, stays composed at zero opacity while idle, and becomes opaque only after a fresh trail frame renders.
- Trails clear on mode exit, session or desktop change, display reconfiguration, license loss, and application exit. The render timer stops when no trail remains.
- Version 1 has no configurable color, width, fade duration, collaboration, saved active state, Windows-key shortcut, or cursor badge. No Excalidraw code, asset, package, or new runtime dependency is included.

### Implementation checklist

- [x] Extract existing trigger fields and handlers into `SettingsWindow.Triggers.cs` without a new settings framework.
- [x] Add the Triggers panel, tray command, shared runtime state, license gate, tooltip, and settings synchronization.
- [x] Add `LaserHotkeyModifiers` and `LaserHotkeyKey` with reset and backward-compatible package import/export behavior.
- [x] Extend the existing global hook with pass-through mouse down/up, shortcut toggle, and cancel notifications.
- [x] Add active-only per-monitor WPF trail overlays and the focused debug self-check.
- [x] Bump assembly, file, and informational versions through 3.4.4. Add real Laser product proof to the public website.

### 3.4.3 Laser shortcut and stale-frame corrections — 2026-08-13

- [x] Add a persisted Hold/Toggle control for the Laser shortcut. Toggle remains the upgrade-safe default.
- [x] Reuse the existing activation-mode vocabulary and settings package import/export path; add no dependency or settings framework.
- [x] Attempt deferred overlay reveal after clearing. Installed 3.4.3 testing showed that hiding and showing the layered window still retained one stale compositor frame; 3.4.4 supersedes this approach.
- [x] Extend the Debug input-policy self-check and settings accessibility smoke coverage.
- [x] Debug build and `./smoke-test.ps1` completed with zero warnings and zero errors.
- [x] Complete the configured Release build, publication, and live artifact verification. Both public installer URLs match SHA-256 `042837150e82936ae5583cd5169012f0b9517c00f5a26e1b6dd33cc8e8758d5a`.
- [x] Complete the 3.4.2 to 3.4.3 installed-app update and installer upgrade test. The update was found and installed, but required a second tray-menu visit and a browser download.
- [ ] Manually verify Hold, Toggle, `Esc`, and pass-through drawing in the installed build.

### 3.4.4 updater and Laser compositor corrections — 2026-08-13

- [x] Replace the two-step tray and browser flow with one update window that downloads automatically, shows progress, and enables Install only after SHA-256 verification.
- [x] Keep installation user-controlled. Launch the visible NSIS installer only after Install is selected, and remove canceled or completed downloads without leaving setup files in Downloads.
- [x] Serialize update prompts and entitlement checks so repeated tray or notification actions cannot start parallel downloads or browsers.
- [x] Keep Laser overlay windows composed at zero opacity instead of hiding them. Clear and repaint the transparent surface before revealing the first new stroke.
- [x] Add updater checksum, size, cleanup, progress, cache-busting, and Laser lifecycle smoke checks without a new runtime dependency.
- [x] Complete Debug, configured Release, installer, site validation, deployment, and the real Release updater-download check. Manifest and cache-busted installer SHA-256 are `2a0f3bc98846df2ad486db0c2d26309bc6ef559e6a0dcad88475160b3e7d973c`.
- [ ] Install 3.4.4 through the existing 3.4.3 updater and verify settings, license data, cursor collections, one Apps & Features entry, and application relaunch.
- [ ] Verify the Laser no longer shows a stale first frame after Off, On, and the first new stroke.
- [ ] Publish a later patch only after 3.4.4 is installed, then use it to verify the new automatic prompt, verified background download, Install action, cancel cleanup, and successful-upgrade cleanup end to end.

## 3.5.0 Laser focus shield and trail duration — 2026-08-20

### Confirmed behavior

- Laser mode becomes a pointer-input mode. While it is active, applications underneath receive no mouse-button, click, drag, or wheel input on any monitor.
- Mouse movement still moves the system pointer. Left-drag draws the laser trail. Right-click, middle-click, extra mouse buttons, and the wheel have no effect on the application underneath.
- The laser overlay never activates or takes keyboard focus. Keyboard input stays with the previously active application. The configured Laser shortcut and `Esc` remain globally observed by rattlepop without suppressing the keyboard events.
- The notification-area icon changes to a clear red laser-active variant while Laser mode is active. The existing tray check mark remains checked and the tooltip includes `Laser on`. No taskbar button or persistent on-screen badge is added.
- The Triggers page adds a `Trail duration` slider inside the existing Laser pointer ruled panel. The range is 0.25 through 3.0 seconds in 0.25-second steps, with a 1.0-second default and an adjacent value label.
- Trail duration is saved across restarts and included in trigger reset and settings package import/export. Older packages that omit it use 1.0 second. Imported values are clamped and snapped to the supported range.
- A duration change applies immediately to active and fading trails. Reducing the duration can expire old samples on the next render frame.
- Existing Hold/Toggle behavior, shortcut recording, `Esc`, license gating, restart-Off state, smoothing, tapering, fixed red color, 4-DIP maximum width, multi-monitor clipping, and concurrent cursor enlargement remain unchanged.

### Implementation plan

- Reuse each existing `LaserOverlayWindow` as the transparent input shield; do not add a second fullscreen-window system, modal dialog, mouse hook, or dependency.
- Extend `WindowUtil` with the minimum native extended-style update needed to toggle `WS_EX_TRANSPARENT` and keep the laser windows non-activating with `WS_EX_NOACTIVATE`. Enable blocking on all monitor windows before Laser mode reports On; restore click-through before mode exit cleanup.
- Keep the overlay surfaces composed at zero opacity when no trail is visible. They still cover and block pointer input across each monitor while Laser mode is On, but the render timer remains stopped when no trail is drawing or fading.
- Route mode exit, `Esc`, Hold release, license loss, session or desktop change, display reconfiguration, and application exit through the same shield-disable and trail-clear path. Do not forward or synthesize blocked mouse input.
- Add one checked-in multi-size active tray icon derived from the existing rattlepop icon, with an unmistakable solid-red laser-state mark that remains clear at notification-area sizes. Cache both icons, switch them with the existing state update, restore the normal icon when Off, and dispose owned icon resources at exit.
- Add the `LaserTrailDurationMilliseconds` user setting with default `1000`. Normalize it to 250–3000 milliseconds in 250-millisecond steps and pass live changes to the shared `LaserTrailState` instead of reading settings during every render frame.
- Add the duration slider and value label to the current Laser pointer panel in `SettingsWindow.xaml`, using existing Signal Rail slider, focus, automation-name, Light, Dark, and System-theme behavior. Keep all handlers in `SettingsWindow.Triggers.cs`.
- Include the duration setting in `TriggerSettingNames` and the existing settings package export/import path. Preserve packages that do not contain the new field.
- Extend the existing focused Debug self-check rather than adding a test framework. Cover duration normalization, 0.25/1.0/3.0-second expiry, live duration changes, input-shield state transitions, restart-Off behavior, and tray-state synchronization.
- Bump assembly, file, and informational versions from 3.4.4 to 3.5.0 during implementation. Do not change or deploy the public website as part of this feature.

### Verification gates

- [ ] Verify on every connected monitor that left-drag draws but cannot select text, press a button, move a window, drag an object, or interact with the desktop underneath.
- [ ] Verify right, middle, extra-button, vertical-wheel, and horizontal-wheel input cannot reach the underlying application while Laser mode is On, and all normal pointer behavior returns immediately when it turns Off.
- [ ] Verify the underlying application retains keyboard focus and receives normal typing while the shield is active. Verify Toggle, Hold, Hold release, and `Esc` control Laser mode without stuck keys or a focused overlay.
- [ ] Verify the active tray icon, check mark, and `Laser on` tooltip stay synchronized for tray, settings, shortcut, `Esc`, Hold release, license loss, session or desktop change, display change, and exit paths. Inspect the icon at 100%, 125%, 150%, and 200% taskbar scaling.
- [ ] Verify 0.25, 1.0, and 3.0-second fades, live slider changes, restart persistence, trigger reset, settings import/export, and older-package fallback.
- [ ] Verify same-screen and cross-monitor drawing at 100%, 125%, 150%, mixed DPI, and negative virtual coordinates. Confirm non-intersected surfaces do not render and all active monitor windows still block pointer input.
- [ ] Repeat the controlled active and idle performance probe. Require zero idle render-timer work, no recurring per-frame allocation, no measurable input-hook regression, and no material regression from the accepted 3.4.1 renderer range before release.
- [x] `./smoke-test.ps1` and `./build.ps1 -Configuration Release -SkipInstaller` pass with zero warnings and zero errors after the root review corrections.
- [x] Build local test installer `dist/rattlepop-setup-3.5.0.exe` with `./build.ps1 -AllowUnconfiguredLicensing`; SHA-256 is `c4cbe030816496c2de4588d23dbd543a1ffbfb508d8ad9414eb0bfa933cf5098`. This test installer must not be published.
- [ ] Rebuild with configured licensing and test the upgrade from installed 3.4.4 while rattlepop is running.

### Approval and implementation workflow

- [x] User approves this 3.5.0 plan.
- [x] After approval, the root agent spawns one `gpt-5.6-luna` subagent at max reasoning effort for the bounded implementation.
- [x] After the subagent finishes, the root agent reviews the complete diff for correctness, input safety, performance, maintainability, and plan compliance; applies the required cancellation-thread and UI-copy corrections; and runs the automated verification gates before handoff.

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

- [x] Reviewed commits `54b4e31` and `a97dba3` across correctness, readability, architecture, security, performance, and test coverage.
- [x] `./build.ps1 -Configuration Release -SkipInstaller` completed for 3.4.2 with zero warnings and zero errors.
- [x] `./website/deploy.ps1 -ValidateOnly` passed all seven static-site tests.
- [x] The updater parser self-check passed against the 3.4.2 Release assembly.
- [x] Live checks returned HTTP 200 for `rattlepop.click` and `shop.rattlepop.click`.
- [x] Before launch, live checks returned the intended HTTP 404 for `/version.json` and `/download/rattlepop-setup.exe`; no unconfigured release was exposed.
- [x] No committed provider secret or API key was found in the reviewed changes.
- [x] `./smoke-test.ps1` passed after closing the running tray application.
- [x] The local download page and release assets now target 3.4.2 and pass the deployment validation.
- [x] The configured Release build and installer completed without `-AllowUnconfiguredLicensing`.
- [x] A silent local upgrade completed with exit code 0, one Apps & Features entry, version 3.4.2, retained cursor data, and persisted local license state after launch.
- [ ] Complete the remaining installed Laser, high-DPI, keyboard, Narrator, activation-celebration, and cursor-latency checks.

## Lemon Squeezy storefront setup

- [x] Correct store `#445857` is approved, identity is Active, Live mode is available, and `shop.rattlepop.click` is connected.
- [x] A PEN bank payout method is connected and the required tax information is submitted.
- [x] Published the store logo, favicon, primary color, product description, and product thumbnail. Email opt-in remains disabled until there is a consent-based newsletter.
- [x] Set `support@rattlepop.click` as the store contact address.
- [x] Published live product `1284326` with Lifetime `2008206`, Monthly `2008208`, and Yearly `2008210` variants at `$15` once, `$2/month`, and `$9.99/year`.
- [x] Enabled license keys on all three live variants with an activation limit of three. Lifetime has no expiry; subscription keys follow the subscription lifecycle.
- [x] Ordered and described the variants with billing period, cancellation, three-device use, and update entitlement.
- [x] Configured the product receipt button for `https://rattlepop.click/download`, added the support address, and set the confirmation redirect to `https://rattlepop.click/thanks`.
- [x] Kept the live product hidden from the Lemon Squeezy storefront. The public site uses the permanent checkout URL `https://shop.rattlepop.click/checkout/buy/6cd71ba4-7dbe-4305-bc9e-3b5633788184`.
- [ ] Verify a customer can recover the license key from the receipt and My Orders.
- [x] Activated `LAUNCH10`: `$5` off Lifetime, limited to 100 redemptions, expiring 2026-09-11 UTC. The verified checkout total is `$10`.
- [x] Kept the reusable `STUDENT8` code in Draft. Create a one-use `$7` discount only after each student is verified, producing the intended `$8` lifetime price.
- [x] Added live store `445857`, product `1284326`, and variant IDs `2008208`, `2008210`, and `2008206` to `LicenseService.cs` from the verified Live dashboard.
- [x] Proved the complete checkout and licensing lifecycle in Lemon Squeezy Test Mode for all three plans. Lemon Squeezy explicitly prohibits real card details for payment testing, so the first genuine customer order becomes the monitored Live confirmation.

## Updater readiness

- [x] Uses a fixed HTTPS manifest URL and version-specific installer filenames on the fixed download host; the manifest cannot supply download URLs.
- [x] Enforces a 60-second manifest and response-header timeout, a 60-second idle timeout for installer downloads, a 64 KiB manifest limit, and a 64 MiB installer limit.
- [x] Rejects malformed versions, ignores equal or older versions, truncates release notes, checks at most once per 24 hours, and notifies once per version.
- [x] Serializes update prompts and validates paid entitlement before downloading the installer.
- [x] Network and HTTP failures are logged and remain non-modal during background checks.
- [x] Published the configured versioned installer, stable `rattlepop-setup.exe`, checksum, and `version.json` together.
- [x] At the 3.4.4 release, verified the manifest and an exact SHA-256 match through the version-query URL used by that Release updater. The version query avoided the previously cached 3.4.3 bare alias. The 3.5.1 development build uses `rattlepop-setup-<version>.exe` to keep each download tied to its manifest.
- [ ] From an installed older build, verify newer, equal, older, malformed, oversized, unavailable, and offline manifests.
- [ ] Verify one prompt per version, one download after repeated clicks, successful licensed install and cleanup, and blocked refunded or expired entitlement.
- [x] Verified the published installer is byte-identical to the locally tested installer. The local upgrade preserves cursor and license data, leaves one Apps & Features entry, and launches 3.4.2.

## Release checklist

### Provider and legal

- [x] Confirm the correct Lemon Squeezy store approval, active identity, and Live mode.
- [x] Confirm a PEN bank payout method is connected.
- [ ] Confirm the payout schedule, minimum, and account-specific fees.
- [ ] Complete the Lemon Squeezy storefront setup above.
- [x] Record the verified live IDs in `LicenseService.cs`; monitor the first genuine Live order after launch.
- [ ] Complete professional legal review.
- [ ] Verify student-proof deletion and support procedures.

### Licensing and updates

- [ ] Verify fresh trial, expiry, clock rollback resistance, and restart persistence.
- [ ] Verify three successful activations and a clear fourth-device failure.
- [ ] Verify offline day-10, day-20, and day-30 behavior.
- [ ] Verify refund or revocation gates activation and update download.
- [ ] Verify deactivation releases a seat.
- [ ] Complete the updater readiness checks above.

### Installer

- [ ] Verify clean Windows 10 installation.
- [ ] Verify clean Windows 11 installation.
- [ ] Verify upgrade preserves settings, license state, and custom collections.
- [ ] Verify historical ClickOnce migration.
- [ ] Verify online and offline uninstall behavior.
- [ ] Audit the final payload and checksum.

### Website and checkout

- [x] Replace the stale release-gate copy and deploy the corrected public pages.
- [x] Enable live checkout links after live product configuration and provider-ID verification.
- [x] Publish the verified installer and `version.json`.
- [ ] Monitor the first genuine customer purchase and activation; do not use real card details for a self-test.
- [ ] Configure a production Meta Pixel and confirm one Purchase event only when paid promotion starts.
- [x] Verify the live download, checksum, policy, support, checkout, and receipt destinations.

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

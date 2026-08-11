# rattlepop release ledger

Last updated: 2026-08-11
Local development version: 3.3.5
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

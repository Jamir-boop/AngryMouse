# rattlepop Commercial Launch Plan

Last updated: 2026-08-05
Target release: rattlepop 3.2.0
Current status: 3.2.0 licensing, the redesigned commercial site, release legal pages, and support templates are implemented. The static site is live on Cloudflare Pages at `rattlepop.click`, but the redesign in the current worktree is not deployed yet. Checkout, `version.json`, the installer, and Meta Pixel remain release-gated. Lemon Squeezy approval, professional legal review, three live variant IDs, live checkout, and end-to-end release verification remain blocked.

## How to use this file

- `[ ]` Not started
- `[-]` In progress
- `[x]` Complete and verified
- Do not mark a phase complete until its exit criteria pass.
- Record material decisions or blockers under the relevant phase instead of creating a second roadmap.

## Immediate next actions

1. Monitor the submitted Lemon Squeezy application and respond to any reviewer request. Do not create another store or account.
2. Obtain professional review of the EULA, privacy policy, refund policy, public brand-only identity, omitted claims-book link, student-verification flow, and lifetime-update wording.
3. After approval, create monthly `$2`, yearly `$9.99`, and lifetime `$15` license-key variants; configure `LAUNCH33` as a `$5` lifetime discount for the first 30 days, receipt email, and post-purchase redirect.
4. Record the live store, product, and all three variant IDs in `LicenseService.cs`; then build without `-AllowUnconfiguredLicensing`.
5. Complete the live purchase, activation, update entitlement, refund/revocation, deactivation, installer, and upgrade tests before private beta.

### Current release blockers

- Lemon Squeezy approval and live-mode access.
- Verified live provider IDs; test IDs must never unblock a production build.
- Final legal review and the manual Phase 2-6 release matrix.

## Locked product decisions

- [x] Proprietary, closed-source, all-rights-reserved product.
- [x] Lemon Squeezy is the first payment and licensing provider; Dodo Payments is the pre-sale fallback.
- [x] Monthly price: **$2/month**.
- [x] Yearly price: **$9.99/year**.
- [x] Lifetime price: **$15**.
- [x] Launch lifetime price: **$10 for the first 30 calendar days**.
- [x] Student lifetime price: **$8**, delivered through individual single-use seven-day codes.
- [x] Fourteen-day full trial with no card or email.
- [x] Three activation instances per license.
- [x] Refresh paid entitlement after day 10, retry at most daily, warn once at day 20, and require validation after day 30.
- [x] Definitive invalid, expired, disabled, refunded, wrong-product, or wrong-variant responses gate immediately without deleting the saved key.
- [x] Validate paid entitlement again before opening the official update download.
- [x] Include every future rattlepop version actually released; do not promise perpetual development.
- [x] Ship unsigned initially.
- [x] Use check-and-notify updates; never auto-download or auto-install.
- [x] Retire the current 2.12.2 binary instead of publishing it as a free legacy version.
- [x] Keep product-owned Adwaita, Adwaita Yellow, Standard, and Standard Black collections and make Standard the fresh-install default.
- [x] First paid Meta test: United States, ages 40-70, desktop-only placements.
- [x] Use a private source repository and the product website for public distribution and support.
- [x] Public legal pages identify the licensor as `Jamir-boop`, operating rattlepop from Peru; the owner chose not to publish an individual name, RUC, address, or claims-book link before legal review.

---

## Phase 0 — Commercial and ownership gates

These tasks block public sale, not product implementation.

### Working notes — 2026-08-04

- Domain RDAP: `rattlepop.com` is registered through 2027-07-04; Google Registry returned `404` for `rattlepop.app`, so it appears unregistered. Availability is not guaranteed until registration completes.
- Exact-word `rattlepop` searches returned no records in the USPTO Trademark Search and no rows in EUIPO's TMview across its default participating offices.
- INDECOPI Class 9 returned 87 phonetic suggestions for `rattlepop`; all four result pages were reviewed and contained no exact or close software-name conflict. INDECOPI's precise search returned zero results for both `rattlepop` and `rattle pop`.
- WIPO Madrid Monitor returned zero international records for `rattlepop`. Its broader spaced search returned unrelated marks containing `rattle` or `pop`. The final naming decision is to keep **rattlepop**. These searches are preliminary clearance evidence, not a legal opinion.
- Lemon Squeezy's current public documentation explicitly lists Peru for bank payouts. It documents a 13-day hold, payouts created on the 1st and 15th, a $50 minimum, a 5% + $0.50 base fee, a 1.5% international-payment surcharge, and a 1% payout fee for non-US bank accounts. Individual approval and account-specific details remain dashboard checks.
- Lemon Squeezy test mode supports checkout and license-key testing before store activation. Live activation requires a business questionnaire, government-ID verification, and store review.
- Repository audit found one shipped code dependency, `Gma.System.MouseKeyHook.dll` 5.7.1 (MIT). All four bundled cursor collections are product-owned.
- `art/PROVENANCE.md` records the owner's confirmation that all first-party project assets are original work, including the editable cursor art and application icons.

### Working notes — 2026-08-05

- Registered `rattlepop.click` through Namecheap. The root hostname is reserved for the product website; `shop.rattlepop.click` is reserved for Lemon Squeezy checkout/store traffic.
- Created the Lemon Squeezy store `rattlepop` with hosted slug `rattlepopapp`, USD currency, tax-inclusive pricing, and Peru seller details. Store activation was submitted and is awaiting review.
- Migrated authoritative DNS to Cloudflare. Lemon Squeezy reports `shop.rattlepop.click` as connected; the public storefront remains unavailable while store activation is in review.
- Created and published a `$10` test-mode product with perpetual license duration and a three-instance activation limit. Test identifiers are store `445857`, product `1268823`, and variant `1984101`; they are evidence only and must not be compiled into a production build.
- Completed a test checkout and public License API activation, validation, product/variant matching, and deactivation. The test refund action did not complete, so refund/revocation remains an explicit live-provider test.
- Submitted the business profile, identity, and Peru bank/CCI payout onboarding. Approval, payout currency, schedule, threshold, and account-specific fees still require confirmation in the approved live dashboard.
- Deployed the framework-free static site under `website/public-site/` to the Cloudflare Pages project `rattlepop`. `rattlepop.click` serves the production deployment over HTTPS, `www` redirects permanently to the apex, and `website/deploy.ps1` validates and replaces future deployments with one command.
- Enabled Cloudflare Email Routing and configured `support@rattlepop.click` to forward to the verified Gmail destination. Delivery from an external sender to Gmail passed.
- Completed Namecheap registrant-contact verification for `rattlepop.click`.
- Added and deployed complete public EULA, privacy, refund, and support pages plus internal response templates. They remain subject to professional legal review before checkout opens.
- Kept `version.json`, the installer, checkout links, and Meta Pixel unavailable until the commercial release gates pass.

### Name, seller, and domain

- [x] Search `rattlepop` in INDECOPI, WIPO, USPTO, and EUIPO software-related classes.
- [x] Record the search date, registries, relevant results, and final naming decision.
- [x] Confirm availability of the selected product domain.
- [x] Register `rattlepop.click` after the name check passes.
- [x] Verify the Namecheap registrant contact before the registration deadline.
- [x] Decide the public brand/publisher text: `rattlepop`, published by `Jamir-boop`.
- [-] Seller identity is recorded with the provider; align contracts, receipts, and public legal notices during legal review.

### Lemon Squeezy onboarding

- [-] Create the Lemon Squeezy store as the actual Peru seller and obtain activation; application submitted, approval pending.
- [ ] Confirm individual-seller approval in the live dashboard.
- [-] Peru bank/CCI payout details were accepted during onboarding; confirm payout currency, schedule, and threshold after approval.
- [ ] Record the dashboard's current card, international, PayPal, refund, chargeback, and payout fees.
- [-] Test-mode checkout, activation, validation, and deactivation pass; refund/revocation remains incomplete.
- [x] Record the test `store_id`, `product_id`, `variant_id`, and response fields required by the application without treating them as production configuration.
- [x] Keep Dodo Payments as a fallback only; the fallback has not been triggered.
- [x] Do not implement or maintain both providers simultaneously.

### Code and asset provenance

- [x] Confirm that the application source is original and retain private evidence of authorship.
- [x] Search source and distributable files for third-party code, art, fonts, binaries, and copied notices.
- [x] Add original Standard and Standard Black collections covering all 14 cursor roles.
- [x] Retain a dated authorship/provenance record for the editable source art.
- [x] Record classic Adwaita and Adwaita Yellow as product-owned artwork.
- [x] Set Standard as the fresh-install default while preserving existing Adwaita selections.
- [x] Confirm the final release contains no unverified asset.

### Legal review gate

- [ ] Identify a reviewer familiar with Peru consumer and data-protection requirements and international software sales.
- [ ] Review the EULA, privacy policy, refund policy, student-verification flow, and lifetime-update wording before checkout goes live.
- [ ] Obtain explicit review of the brand-only public identity and the decision not to publish a claims-book link.

### Phase 0 exit criteria

- [x] Product name and domain are cleared and recorded.
- [ ] A payment/licensing provider is approved and tested.
- [ ] Replace the zero Lemon Squeezy store, product, and variant IDs with the verified production values.
- [ ] Complete a live test purchase, activation, validation, update entitlement, refund/revocation, and deactivation cycle.
- [ ] Build the publishable installer without `-AllowUnconfiguredLicensing`.
- [x] All bundled assets have verified provenance.
- [ ] The legal seller identity is known.

---

## Phase 1 — Repository, identity, and build hygiene

### Repository baseline

- [x] After explicit Git authorization, initialize a private Git repository.
- [ ] Preserve a private offline backup before deleting generated artifacts.
- [x] Confirm `.gitignore` excludes `bin/`, `obj/`, both `publish/` trees, `packages/`, `dist/`, certificates, and secrets.
- [x] Remove root `publish/` and `rattlepop/publish/`.
- [x] Remove generated `rattlepop/bin/` and `rattlepop/obj/` outputs.
- [x] Remove the restored `packages/` directory and verify restore fetches only MouseKeyHook 5.7.1.
- [x] Do not publish or archive the current 2.12.2 binary.

### Remove ClickOnce and stale product identity

- [x] Remove ClickOnce publish properties from the project.
- [x] Remove the stale manifest certificate thumbprint.
- [x] Remove the Mage signing targets and machine-specific certificate requirement.
- [x] Correct `app.manifest` identity from `MyApplication.app` to `rattlepop`.
- [x] Remove the README's detached-fork statement.
- [x] Replace source-facing legacy product names with rattlepop.
- [x] Search for stale legacy product and author names; review every source occurrence instead of deleting required attribution blindly.
- [x] Remove the dead About/GitHub action; add a Website action only after the product domain is live.

### Versioning and settings migration

- [x] Set assembly, file, and product version to `3.2.0.0` / `3.2.0`.
- [ ] Rename the cursor package constant to `CursorPackageFormatVersion`.
- [ ] Keep the cursor package format at `2.12.2` unless its archive schema changes.
- [x] Add first-run `Properties.Settings.Default.Upgrade()` handling so user preferences survive application upgrades.
- [x] Ensure the upgrade marker resets correctly after each version migration.

### Legal and dependency files

- [x] Add proprietary `LICENSE.txt` using the current publisher identity; replace it with the legal seller identity before sale if different.
- [x] State that reverse-engineering restrictions apply except where applicable law requires otherwise.
- [x] Add `THIRD-PARTY-NOTICES.txt` with the complete MouseKeyHook 5.7.1 MIT notice.
- [ ] Audit the final payload and add any additional required notices found during the audit.
- [x] Add this progress plan as `plan.md`.

### Phase 1 exit criteria

- [x] A clean restore and Release build work without ClickOnce, Mage, or a local certificate.
- [ ] The distributable source and resources contain no stale product identity, and every retained asset has recorded provenance.
- [x] The sanitized project has a private version-control checkpoint (`7e09efc`).

---

## Phase 2 — Trial and licensing

Use .NET Framework APIs only. Do not add a licensing framework, provider interface, backend, or hardware fingerprint.

### Application paths and local state

- [x] Add `AppPaths.RoamingRoot()` for existing cursor collections and logs under `%APPDATA%\rattlepop`.
- [x] Add `AppPaths.LocalRoot()` for machine-local licensing and update state under `%LOCALAPPDATA%\rattlepop`.
- [x] Repoint existing duplicated path construction to `AppPaths`.
- [x] Store licensing state in `%LOCALAPPDATA%\rattlepop\license.json`.
- [x] Store the DPAPI-protected key, instance/install IDs, trial clocks, plan/variant, last validation/attempt clocks, and one-time notification flags.
- [x] Protect the key with Windows DPAPI `CurrentUser`.
- [x] Do not store customer email, raw hardware identifiers, or `MachineGuid`.

### Trial rules

- [x] On first run, write `firstRunUtc` to both `license.json` and `HKCU\Software\rattlepop`.
- [x] Track `lastSeenUtc` in both locations to resist simple clock rollback.
- [x] Use the earliest available first-run value and the latest observed clock value.
- [x] Allow all features for fourteen calendar days.
- [x] After expiry, keep the tray application running but block cursor activation until licensed.
- [x] Treat this as casual reset resistance, not tamper-proof DRM.

### License service

- [x] Add one concrete `LicenseService`; every provider HTTP request and provider DTO stays in this file.
- [x] Use one static `HttpClient` with a ten-second timeout.
- [x] Implement form-encoded `activate`, `validate`, and `deactivate` calls.
- [x] Parse success, definitive invalidity, provider error, malformed response, timeout, and network failure distinctly.
- [x] Verify the expected Lemon Squeezy `store_id`, `product_id`, and one of the three paid `variant_id` values after activation and validation.
- [x] Use the random persistent installation ID as the activation instance name.
- [x] Never log a complete license key, customer email, or sensitive response body.
- [x] Keep test product IDs out of Release builds.
- [x] Refresh paid licenses after day 10, warn once at day 20, and gate after day 30 without a successful validation.
- [x] Preserve and display monthly, yearly, lifetime, or migrated-unknown plan status.

### License state and UI

- [x] Add `LicenseState.Initialize()` to load local state without network access.
- [x] Keep `LicenseState.IsAllowed` cached, side-effect free, and safe to call from activation paths.
- [x] Add activation, deactivation, trial-days-remaining, and update-entitlement operations.
- [x] Add a License tab to the existing Settings window.
- [x] Show status, trial days, key entry, Activate, Deactivate, Buy, EULA, privacy, and support actions.
- [x] Do not create a separate activation window.
- [x] Add licensed/trial status to the tray tooltip and menu.
- [x] Show one tray notification when the trial expires.

### Activation gate

- [x] Gate the shared cursor-activation flow once, covering shake, hotkey, and double-Ctrl.
- [x] Always process release/`false` events even while unlicensed.
- [x] When a denied `true` event arrives, reset detector toggle/held/transient state before returning.
- [x] Focus the existing License tab when an expired user attempts activation.
- [x] Throttle repeated prompts so continuous movement cannot open or focus the UI repeatedly.

### Deactivation and uninstall contract

- [x] Deactivate remotely before clearing local activation during ordinary in-app deactivation.
- [x] Preserve local activation when the provider or network is unavailable.
- [x] Add `rattlepop.exe --deactivate-and-exit` for installer use.
- [x] Return exit code `0` for success or no active license.
- [x] Return exit code `2` for remote/network failure and retain local state.

### Phase 2 exit criteria

- [ ] Trial, activation, restart, upgrade persistence, device limit, and deactivation tests pass.
- [x] Debug self-checks cover trial boundaries, rollback resistance, state transitions, protected storage recovery, provider response classification, the activation gate, and deactivation exit behavior.
- [x] Ordinary startup refreshes only when a paid license is at least ten days past its last successful validation.
- [x] All three activation gestures share the verified `OnMouseShake` gate after trial expiry.

---

## Phase 3 — Remote update check and entitlement gate

### Static update service

- [x] Add `UpdateCheck` using a fixed HTTPS URL on the product domain.
- [x] Check in the background at startup without blocking application initialization.
- [x] Check at most once every 24 hours.
- [x] Leave `ServicePointManager.SecurityProtocol` unset so .NET uses operating-system TLS defaults.
- [x] Use this public schema:

```json
{
  "version": "3.0.1",
  "notes": "Maintenance and reliability improvements."
}
```

- [x] Compile the download domain/path into the application; do not accept a remote arbitrary download URL.
- [x] Compare with the executing assembly version.
- [x] For a newer version, show one tray balloon and a persistent tray-menu download action.
- [x] For equal, older, malformed, 404, timeout, or offline results, show no automatic error dialog and write diagnostics only.

### Update entitlement behavior

- [x] Allow an active trial user to open the update page without a paid-license check.
- [x] Direct an expired trial user to the License tab.
- [x] Validate an activated license when refresh is due and again when the user chooses Download.
- [x] Open the fixed update page only after successful validation.
- [x] If update validation is invalid, revoked, refunded, malformed, or unreachable, deny the update; ordinary offline use follows the 20/30-day refresh window.
- [x] Do not clear local activation after a failed update-entitlement check.

### Phase 3 exit criteria

- [ ] Version comparison and failure behavior pass without startup delays or user-facing network errors.
- [ ] Paid validation occurs on schedule and at the update-download action without duplicate requests.
- [ ] A revoked license gates immediately; an offline license follows the verified 20/30-day warning and gate behavior.

---

## Phase 4 — Build pipeline, installer, and CI

### Reproducible build

- [x] Add `build.ps1` that performs NuGet restore, Release MSBuild, and NSIS compilation.
- [x] Read the product version from the built executable for installer metadata and filenames.
- [x] Generate `dist/rattlepop-setup-<version>.exe`.
- [x] Generate stable `dist/rattlepop-setup.exe` for the fixed update-download URL.
- [x] Generate a SHA-256 checksum beside the installer.
- [x] Generate the deployable `version.json` from the same assembly version.
- [x] Derive assembly, installer, and update metadata from that single version value.
- [x] Verify current 3.2.0 Debug and Release builds locally with zero warnings or errors; the production installer remains intentionally blocked while provider IDs are zero.

### NSIS installer

- [x] Add `installer/rattlepop.nsi` for commercially usable NSIS 3.
- [x] Reuse project GUID `{B26D41E8-024D-42A1-8387-E6FDD9F27A8D}` as the fixed Apps & Features key.
- [x] Add `rattlepop.exe --shutdown` so upgrades close the existing tray process cleanly and wait for exit.
- [x] Use `RequestExecutionLevel user` and install to `$LOCALAPPDATA\Programs\rattlepop`.
- [x] Configure product name, publisher, website, support URL, setup icon, uninstall icon, and version metadata.
- [x] Use `LICENSE.txt` as the installer license page.
- [x] Defer custom wizard bitmap artwork.
- [x] Check .NET Framework release value `>= 461808`; show the official prerequisite link if missing.
- [x] Detect legacy ClickOnce only when the exact uninstall key, `dfshim` command shape, and public-key token match the known historical entry.
- [ ] Test migration against the actual historical `2.12.1.0` ClickOnce manifest.
- [x] Never uninstall based only on a display-name substring.
- [x] Include `rattlepop.exe`, `Gma.System.MouseKeyHook.dll`, config, all four built-in cursor collections, `LICENSE.txt`, and `THIRD-PARTY-NOTICES.txt`.
- [x] Remove stale installed bundled cursor resources before copying the current four collections during upgrade.
- [x] Offer Start Menu, desktop shortcut, and Run at startup options.
- [x] Reuse the same HKCU startup value as the application.
- [x] Preserve user data by default during uninstall.
- [ ] Offer optional data removal after best-effort `--deactivate-and-exit`.
- [x] Report failed deactivation but never block uninstall.

### CI

- [ ] Add one Windows CI workflow for restore, Release build, and self-checks on pushes and pull requests.
- [ ] On version tags, build the unsigned installer and checksum as private workflow artifacts.
- [ ] Keep provider IDs configurable at build time if needed, but never add a Lemon Squeezy account API secret to the executable or repository.

### Phase 4 exit criteria

- [ ] A clean Windows build machine produces the same complete installer with one command.
- [ ] Fresh install, upgrade, ClickOnce migration, uninstall, shortcuts, startup option, and Apps & Features behavior pass.
- [ ] Installer payload contains no Debug files, stale executables, certificates, or undeclared dependency.

---

## Phase 5 — Store, website, support, and legal pages

### Lemon Squeezy production configuration

- [-] Use one product with monthly `$2`, yearly `$9.99`, and lifetime `$15` license-key variants; live creation awaits store approval.
- [-] Enable license generation with three activations on every variant; subscription expiry follows Lemon Squeezy and lifetime has no expiry.
- [x] Reverify `shop.rattlepop.click` after the DNS migration; Lemon Squeezy reports the domain as connected.
- [ ] Configure `LAUNCH33` as `$5` off lifetime with an end date exactly 30 days after launch, producing the `$10` launch price.
- [ ] Create student lifetime codes individually: `$7` off, single use, seven-day expiry, producing the `$8` price.
- [ ] Accept an institution-issued address or current enrollment proof; do not require `.edu` globally.
- [x] Define deletion of student proof after issuing or refusing a code in the public policy and support process.
- [ ] Configure receipt email with key, Windows download, SmartScreen instructions, support, EULA, privacy, and refund links.
- [ ] Configure `/thanks` as the post-purchase redirect.
- [ ] Enable Lemon Squeezy's native Meta Pixel integration.
- [ ] Confirm exactly one Purchase event occurs after a successful hosted checkout.

### Website

- [x] Rebuild and validate the shared public-site visual system under `website/` with a real-product proof hero, three-step explanation, features, cursor collections, pricing, PowerToys comparison, SmartScreen guidance, FAQ, support, policy pages, gated download, thanks page, and matching social card.
- [x] Publish through Cloudflare Pages Direct Upload, attach `rattlepop.click`, and redirect `www` permanently to the apex.
- [x] Use the owner's clean 6-second real-product recording on the homepage and `/go/shake/`, with the enlarged yellow cursor retained as the poster and final frame.
- [-] Live trial installer, checkout URLs, and production Meta Pixel ID remain gated.
- [ ] Position rattlepop against PowerToys without attacking or misrepresenting it.
- [x] Present monthly `$2`, yearly `$9.99`, regular lifetime `$15`, 30-day launch lifetime `$10`, and verified-student lifetime `$8` truthfully.
- [x] Do not use a fake countdown or claim the regular price was previously charged.
- [x] Add unsigned SmartScreen steps and explain the confirmation path.
- [x] On mobile, state clearly that installation requires a Windows PC.
- [x] Add student instructions, support address, full EULA, privacy and refund pages, and homepage legal links; final professional legal review remains.
- [-] Publish the release-gated download page now; keep `version.json` and the installer absent until the provider and release tests pass.
- [x] Keep `/thanks` informational; do not fire a Purchase event there.
- [x] Consent-gate optional Meta Pixel loading and leave it disabled until a production Pixel ID is supplied.

### Support

- [x] Configure `support@rattlepop.click` through Cloudflare Email Routing and verify external delivery to Gmail.
- [x] Prepare short responses for activation limits, lost seats, offline update validation, SmartScreen, refunds, student verification, update failures, and privacy requests.
- [ ] Define a manual process for resetting a stranded activation instance.

### Legal documents

- [x] EULA: non-transferable use on three installations, proprietary ownership, applicable-law exception, warranty/liability limits, termination, and governing-law wording.
- [x] Define lifetime updates as every future rattlepop version actually released, without an obligation to continue development indefinitely.
- [x] Privacy: document license key, random installation ID, Lemon Squeezy, Cloudflare logs/email, Meta Pixel/consent storage, support, student proof, retention, processors, transfers, rights, and contact details.
- [x] Consent-gate landing-page Meta tracking where required.
- [x] Refund policy: 14 calendar days for every initial or renewal charge, plus instructions for requesting a refund.
- [x] Do not claim Lemon Squeezy absorbs chargebacks; account for dispute deductions and fees.
- [ ] Complete legal review before enabling production checkout.

### Phase 5 exit criteria

- [ ] A real low-value production purchase delivers the correct key and receipt.
- [ ] Checkout, activation, download, support, refund, and tracking flows work end to end.
- [ ] Legal pages accurately describe every production data flow.

---

## Phase 6 — Verification and private beta

Verification note — 2026-08-05: `smoke-test.ps1` passed with zero-warning Debug and Release builds, licensing self-checks, cursor refresh, bundled-collection validation, and the live upgrade shutdown handoff. The production installer guard correctly refuses zero provider IDs. The live website returns HTTP 200 for every public route, keeps release artifacts at HTTP 404, and scores 100 in Lighthouse accessibility, best practices, and SEO on mobile and desktop.

### Automated and self-check coverage

- [x] Add framework-free licensing self-checks following the application's existing Debug self-check pattern.
- [x] Cover fresh trial, expiry, earliest first-run selection, monotonic clock handling, protected state, provider classification, active license, activation gating, and deactivation exit behavior.
- [x] Add an update self-check for newer, equal, older, and malformed versions.
- [x] Add a cursor-refresh self-check proving bundled art updates preserve user assignments, hotspot settings, and imported cursor files.
- [x] Add a smoke test for the live single-instance shutdown handoff used by upgrades.
- [x] Add a smoke test verifying all four built-in collections contain 14 PNGs and copy to build output.
- [ ] Keep checks framework-free unless their limits become measurable.

### Licensing tests

- [ ] Backdate JSON and HKCU by fifteen days; verify all activation gestures are blocked.
- [ ] Reset only JSON; verify the registry copy keeps the trial expired.
- [ ] Move the system clock backward; verify the trial does not extend.
- [ ] Activate a test key and verify one instance appears in Lemon Squeezy.
- [ ] Activate three installations and verify the fourth fails clearly.
- [ ] Stay offline after paid activation; verify refresh begins after day 10, warns once after day 20, and gates after day 30 without a successful validation.
- [ ] Refund/revoke the test order and verify the next definitive invalid response gates activation and denies the update without deleting the saved key.
- [ ] Deactivate in-app and verify the seat becomes available.

### Update tests

- [ ] Higher `version.json` produces one notification and Settings status.
- [ ] Equal/older version produces no notification.
- [ ] Malformed JSON, 404, TLS failure, timeout, and offline state produce no dialog or crash.
- [ ] Confirm the JSON cannot redirect to a different domain.

### Installer tests

- [ ] Verify all 14 Adwaita Yellow role hotspots manually, especially Help, Hand, Up arrow, and App starting.
- [ ] Clean Windows 10 VM: install without UAC and verify icons and Apps & Features.
- [ ] Clean Windows 11 VM: repeat fresh-install verification.
- [ ] Upgrade 3.0.0 to 3.0.1; verify one Apps & Features entry, preserved license and unrelated settings, plus the one-time tuned cursor defaults migration.
- [ ] Install historical ClickOnce 2.12.1; verify the new installer offers only the known legacy removal.
- [ ] Uninstall online; verify best-effort seat release.
- [ ] Uninstall offline; verify removal continues and retained data permits a later retry.
- [ ] Test optional full data removal separately.

### Website and checkout tests

- [x] Test desktop and mobile layouts, keyboard navigation, visible focus, contrast, and the current static visual alternative; live Lighthouse accessibility passes at 100 on both viewports.
- [x] Visit `/thanks` directly; verify no Purchase event while Meta Pixel is disabled.
- [ ] Complete one hosted checkout; verify exactly one Purchase event.
- [ ] Verify Pixel consent behavior in applicable regions.
- [-] Verify all policy, support, and release-gated download links; checkout links await live products.

### Private beta

- [ ] Recruit five to ten Windows users matching or adjacent to the first audience.
- [ ] Observe install, SmartScreen, first run, trial, activation, and cursor discovery without coaching.
- [ ] Record only actionable friction and support questions; do not add in-app telemetry.
- [ ] Fix release-blocking defects and repeat affected tests.

### Phase 6 exit criteria

- [ ] All automated checks and manual release scenarios pass.
- [ ] No beta user is blocked by an unexplained installer, trial, activation, or update state.
- [ ] Final installer checksum and payload audit are recorded.

---

## Phase 7 — Organic launch and paid marketing

### Creative and positioning

- [ ] Record one 6-9 second vertical demo with a visible first-second problem and immediate cursor-growth payoff.
- [ ] Produce three to five variants using different desktop contexts and hook text.
- [ ] Use universal-annoyance language such as `Lost your mouse pointer again? Shake it. It grows.`
- [ ] Never imply knowledge of eyesight, disability, health, or age-related impairment.
- [ ] Highlight custom cursor roles, packs, hotkeys, themes, per-monitor DPI, and focused lightweight use.
- [ ] Reuse the demo on the landing page and suitable organic channels.

### Organic launch

- [ ] Publish the product page, installer, checkout, and support flow before promotion.
- [ ] Check each community's current self-promotion rules before posting.
- [ ] Launch organically through suitable Windows/software communities and short-video platforms.
- [ ] Record installs, purchases, refunds, support volume, and recurring SmartScreen complaints.
- [ ] Do not start paid advertising until organic buyers complete the full flow successfully.

### First Meta test

- [ ] Configure one United States campaign, ages 40-70, all genders.
- [ ] Use manual desktop-only placements because the product is Windows-only.
- [ ] Use broad targeting without health, disability, or eyesight interests/copy.
- [ ] Use the Sales objective and Lemon Squeezy Purchase event.
- [ ] Create one ad set with three to five creatives.
- [ ] Set `$10/day` and a hard `$100` total cap.
- [ ] Stop after `$50` without a purchase.
- [ ] Do not scale until at least ten non-refunded purchases produce blended CPA `<= $3`.
- [ ] If the launch price cannot support acquisition, stop ads and inspect measured funnel friction.
- [ ] End the launch discount on schedule; retest at $10 only after correcting a demonstrated bottleneck.

### Phase 7 exit criteria

- [ ] Organic customers can purchase, install, activate, and obtain support without manual rescue.
- [ ] Paid-test spend and outcome are recorded, including CPA and refunds.
- [ ] A written go/stop decision is made before any additional ad spend.

---

## Phase 8 — Ongoing release operations

- [ ] Before each release, update assembly version and release notes once.
- [ ] Run the clean build, automated checks, installer matrix, payload audit, and checksum generation.
- [ ] Upload installer and `version.json` only after verification.
- [ ] Verify the live download and update-entitlement flow from a clean machine.
- [ ] Keep encrypted periodic exports of Lemon Squeezy orders, licenses, and customer records needed for provider continuity.
- [ ] Review refunds, chargebacks, support load, activation resets, conversion, and SmartScreen complaints monthly.
- [ ] Review dependencies and third-party notices before every dependency upgrade.
- [ ] Reassess code signing or Microsoft Store distribution only when measured unsigned-install drop-off justifies the cost and operational work.
- [ ] If Lemon Squeezy migration becomes necessary, plan customer entitlement migration and communication; do not treat it as only a source-file replacement.

---

## Key operating assumptions

- Paid builds refresh entitlement after day 10, warn after day 20, and gate after day 30 without a successful validation; definitive invalid or refunded responses gate immediately.
- The official update-link check is an additional entitlement check, not strong DRM. A copied download URL is accepted as a limitation.
- The application contains no analytics or telemetry SDK.
- Website and checkout data flows are still personal-data processing and must remain disclosed.
- English is the only launch language. Localization follows demonstrated demand.
- The source repository remains private.
- No public legacy binary, public issue repository, backend, auto-updater, custom licensing framework, or custom installer artwork is part of 3.0.
- Unsigned SmartScreen warnings may recur for every release and may be unavoidable on restricted systems.

## Current official references

- Lemon Squeezy supported countries: <https://docs.lemonsqueezy.com/help/getting-started/supported-countries>
- Lemon Squeezy payouts: <https://docs.lemonsqueezy.com/help/getting-started/getting-paid>
- Lemon Squeezy fees: <https://docs.lemonsqueezy.com/help/getting-started/fees>
- Lemon Squeezy License API: <https://docs.lemonsqueezy.com/api/license-api>
- Lemon Squeezy license verification guidance: <https://docs.lemonsqueezy.com/guides/tutorials/license-keys>
- Lemon Squeezy Meta analytics: <https://docs.lemonsqueezy.com/help/online-store/analytics>
- Lemon Squeezy refunds and chargebacks: <https://docs.lemonsqueezy.com/help/payments/refunds-chargebacks>
- Lemon Squeezy 2026 platform update: <https://www.lemonsqueezy.com/blog/2026-update>
- Microsoft .NET TLS guidance: <https://learn.microsoft.com/en-us/dotnet/framework/network-programming/tls>
- Microsoft SmartScreen reputation: <https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation>
- Microsoft Artifact Signing eligibility: <https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart>
- Microsoft PowerToys Mouse Utilities: <https://learn.microsoft.com/en-us/windows/powertoys/mouse-utilities>
- Microsoft .NET Framework version detection: <https://learn.microsoft.com/en-us/dotnet/framework/install/versions-and-dependencies>
- NSIS license: <https://nsis.sourceforge.io/Docs/AppendixI.html>
- NSIS users manual: <https://nsis.sourceforge.io/Docs/>
- Cloudflare Pages custom domains: <https://developers.cloudflare.com/pages/configuration/custom-domains/>
- Cloudflare Pages Direct Upload: <https://developers.cloudflare.com/pages/how-to/use-direct-upload-with-continuous-integration/>
- Cloudflare Email Routing: <https://developers.cloudflare.com/email-routing/get-started/enable-email-routing/>
- Peru personal-data regulation: <https://www.gob.pe/institucion/anpd/campañas/128319-nuevo-reglamento-de-proteccion-de-datos-personales>
- Meta audience/device targeting: <https://www.facebook.com/help/157306091096340>

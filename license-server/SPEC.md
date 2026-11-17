# rattlepop license server: spec (draft 2026-11-17)

## Decisions (owner, 2026-11-17)

- Own license server + merchant of record (MoR). Primary MoR: **Creem**. Backup: **Dodo Payments**. The owner has no RUC, so Creem approval is not certain.
- Prices: Lifetime $15 (launch coupon to $10), Monthly **$3**, Yearly $9.99. 3 devices per license.
- Paid sales start only after the move. There are no Lemon Squeezy customers to migrate. The owner key is the only key.

## Shape

- One Cloudflare Worker, `rattlepop-license`, with a D1 database, on `https://license.rattlepop.click`. It is separate from the static site, so the site's CSP and release gates do not change.
- The MoR creates the license key and sends it to the buyer: on the receipt, in the customer portal, and by email. Our server receives the key value in the MoR webhook and stores it. The app talks only to our server. So:
  - we do not send email;
  - `/thanks/` does not look up keys;
  - when we change the MoR, only the webhook adapter changes.
- No signed license files. The app already allows 30 days offline after the last successful validation. The server's answer over HTTPS is the source of truth, as it is today.

## Data (D1)

- `licenses`:
  - `id`, `key_hash` (SHA-256 hex of the normalized key, unique), `key_last4`
  - `plan` (`lifetime` | `monthly` | `yearly`)
  - `status` (`active` | `inactive`)
  - `max_devices` (default 3)
  - `merchant` (`creem` | `dodo` | `manual`), `merchant_ref` (order or subscription ID)
  - `period_end` (null for lifetime), `created_at`, `updated_at`
- `activations`: `id` (random UUID, this is the `instance_id`), `license_id`, `install_id`, `created_at`, `last_seen_at`. A license and install_id pair is unique.
- `webhook_events`: `merchant`, `event_id` (unique pair), `received_at`. Used for idempotency.

Store only the hash of the key, never the plain key. Normalize a key as trimmed and uppercase.

## App API (JSON over HTTPS, `POST`, body max 4 KB)

| Endpoint | Request | Success (200) |
|---|---|---|
| `/v1/activate` | `{ "license_key", "install_id" }` | `{ "instance_id", "plan", "status": "active" }`. If the install already has an activation, return that activation again. If a new install would go over `max_devices`, answer 409 `device_limit`. Count only activations with `last_seen_at` in the last 60 days, so a dead PC frees its seat. |
| `/v1/validate` | `{ "license_key", "instance_id" }` | `{ "instance_id", "plan", "status" }`. Updates `last_seen_at`. |
| `/v1/deactivate` | `{ "license_key", "instance_id" }` | `{ "deactivated": true }`. An unknown instance also gives 200, which is idempotent. |

Errors: `{ "error": "<code>" }` with 400 `bad_request`, 404 `not_found` (unknown key or instance), 403 `inactive` (refunded, cancelled and ended, or disputed), 409 `device_limit`, 429 `rate_limited`, 500 `server_error`. Do not show whether a key exists beyond `not_found`.

**Rate limit:** about 30 requests per minute per IP on `/v1/*`. Use the Workers Rate Limiting binding. Do not build a custom limiter.

## Webhooks

- `POST /webhooks/creem`:
  - Verify `creem-signature`: the HMAC-SHA256 hex of the raw body with `CREEM_WEBHOOK_SECRET`, compared in constant time.
  - Deduplicate by event ID.
  - Events:
    - `checkout.completed`: create or update the license from `license_keys[].key`, map the product ID to a plan, and store the order or subscription ID. Store no email.
    - `subscription.active` or `subscription.paid`: set active and `period_end`.
    - `subscription.canceled`, `subscription.expired` or `subscription.unpaid`: no change. Creem does not treat these as terminal (payment retries continue), so `period_end` plus grace ends the license.
    - `refund.created` or `dispute.created`: set inactive.
  - Unknown events: 200, and no change.
- The Dodo adapter (`/webhooks/dodo`, Standard Webhooks signature) is built only if Creem rejects the owner. Keep the adapter boundary small: one function per MoR that turns a verified payload into `{event_id, action, key?, plan?, ref, email?, period_end?}`.
- Product-to-plan mapping comes from Worker vars (`CREEM_PRODUCT_LIFETIME`, `CREEM_PRODUCT_MONTHLY`, `CREEM_PRODUCT_YEARLY`). Secrets are only in Worker secrets, never in the repo.

## Status rule

A license is valid when `status = active` and (`period_end` is null or `period_end` + 3 days grace > now).

## Owner key

A `license-server/scripts/add-manual-license.mjs` script (or a documented `wrangler d1 execute` command) inserts a `manual` lifetime license from a key given on the command line. There is no admin HTTP endpoint.

## App changes (rattlepop 3.6.0)

- `LicenseService.cs`:
  - Change the base URL to `https://license.rattlepop.click/v1/`, with JSON bodies.
  - Map `plan` to `LicensePlanKind`.
  - Remove the Lemon Squeezy store, product and variant IDs.
  - Keep the result types. Classify failures like this:
    - **Invalid** only when the body is our JSON with a known `error` code:
      - on activate and deactivate: `not_found`, `inactive` or `bad_request`;
      - on validate: only `inactive`. There, `not_found` and `bad_request` are Unavailable, so a server fault such as a wrong or empty database does not lock every paid user at once.
    - A 200 validate answer that does not match the instance, or that is not `active`, is Error.
    - **Device limit:** 409 with `device_limit`. Show a clear message.
    - **Unavailable:** any other non-2xx answer (an HTML 404 or 403 from the edge, 429, 5xx), or a timeout. The 30-day window then applies.
    - On the server, every internal failure is a 5xx.
  - The `not_found` message on activate says: "Key not found. If you bought in the last few minutes, wait a minute and try again."
  - Keep the 10 s timeout and the 64 KB response cap.
- `LicenseState.cs`: raise `SchemaVersion` to 3.
  - Files of version 1 and 2 must still load (today `:926` accepts only 1 or the current version).
  - On a load from version 2 or lower, keep `FirstRunUtc`, `LastSeenUtc`, `InstallId` and `TrialExpiryNotified`.
  - Clear the key, `InstanceId`, `VariantId`, `PlanKind`, `LastValidatedUtc` and `EntitlementInvalid`. The message asks for the key again.
  - Replace the old "fresh validation window" migration at `:227-235`.
  - Keep the trial and offline rules as they are.
- `App.xaml.cs:922` update gate: a Licensed user can download an update when the server is Unavailable. Only Invalid blocks it.
- `build.ps1`: the release gate checks for a non-empty HTTPS base URL in place of the five Lemon Squeezy IDs.
- Text: `LicensePanel`, `LICENSE.txt`, and the smoke test where it names Lemon Squeezy.
- Version bump and installer, as the AGENTS.md rule says.

## Website changes (after a merchant approves)

- Checkout links go to the merchant: 3 products and the launch coupon.
- Monthly is $3.
- Privacy, refund, EULA, support and thanks text names the new merchant.
- `deploy.ps1` pins and the tests.

## Tests

- **Server:** `node --test` against the Worker's `fetch` handler. For D1, try wrangler's `getPlatformProxy()` first (a real local D1). Use a small `node:sqlite` shim only if that does not work, and report why. No new dependency beyond `wrangler`. HMAC checks use `crypto.subtle.verify`, never a hand-written comparison.
- **Server test cases:** signature (valid, bad, missing), an activation older than 60 days does not count against the limit, idempotency, each event action, activate/validate/deactivate, device limit, inactive, the period end and grace rule, bad input, and that only key hashes are stored.
- **App:** the existing debug self-check, updated to the new response shape. Add cases for:
  - an HTML 404 from the edge, which is Unavailable and not Invalid;
  - a version 2 trial file, where the trial days stay;
  - a version 2 licensed file, which goes to "enter your key".

## Before you build

Confirm in the Creem docs or the test-mode payload that `checkout.completed` contains the license key value and the subscription ID. If it does not, stop and report.

## Later (do not build now)

Lifetime licenses that need no refresh, a way to catch renewal webhooks that never arrived, the Dodo adapter, and an admin endpoint.

## One-way doors (owner only)

- The owner approves these: the Worker deploy, the DNS record, creating D1, the secrets, the merchant accounts, the 3.6.0 release, and the website switch.
- 3.6.0 and the checkout switch go out on the same day, after the live server passes one test-mode purchase with activate, validate and deactivate.

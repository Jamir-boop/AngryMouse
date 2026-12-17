# Payment provider migration plan (draft, 2026-11-17)

Lemon Squeezy stops all transactions on **2027-03-31**. Its docs do not say that the License API continues after that date, so this plan assumes that it stops. The replacement it recommends, Stripe Managed Payments, does not accept sellers in Peru and does not issue license keys.

## What depends on Lemon Squeezy

- **App licensing:**
  - `rattlepop/Licensing/LicenseService.cs:64-73` holds the store, product and variant IDs and the activate, validate and deactivate endpoints.
  - The plan (Lifetime, Monthly or Yearly) comes only from `variant_id` (`:446-463`).
  - `license.json` stores the Lemon Squeezy `instanceId` and `variantId`.
  - A paid user gates to Expired 30 days after the last successful validation (`LicenseState.cs:35-38`). Lifetime buyers gate too.
- **Updates:** `App.xaml.cs:922` validates the license before it offers an update. When Lemon Squeezy is down, paid users cannot update. So the fix must ship well before 2027-03-31.
- **Release gate:** `build.ps1:43-54` requires the five Lemon Squeezy ID constants.
- **Website:**
  - The checkout URL and `LAUNCH10` are on home, `/go/shake/` and `/download/`. `deploy.ps1:64-66` and `tests/static-site.test.mjs:33,52` pin them.
  - Pages that name Lemon Squeezy: privacy, refund (merchant of record), EULA, support and thanks.
- **Legal and docs:**
  - `LICENSE.txt:18-19,67` names Lemon Squeezy, and the installer bundles this file.
  - Other files: `plan.md` (storefront section), `PRODUCT.md:34`, `marketing.md` and `support-templates.md`.
- **Customers today:** the dashboard showed $0 revenue and 0 orders in the last 30 days. The only key in use is the owner's (`OWNER100`). If this is still true at the switch date, the migration has almost no customer data to move.

## Options

| | A. Dodo Payments (native keys) | B. Polar (native keys) | C. Merchant of record + own license server |
|---|---|---|---|
| Peru, individual | Yes | Yes, through Stripe Connect Express (the business type is not checked) | Depends on the merchant of record |
| Fees (published) | 4% + 40¢, +1.5% international, +0.5% on subscriptions | 5% + 50¢, +1.5% non-US cards, plus payout fees | Depends on the merchant of record; the server is about $0 to $5/month |
| License API | activate, validate, deactivate; same shape as Lemon Squeezy | activate, validate, deactivate | We build it (Cloudflare Worker, signed 30-day license) |
| Lemon Squeezy key import | Yes (`dodo-migrate`; activations are not imported) | No | Yes (we own the data) |
| PayPal | Yes (+3%) | No | Paddle: yes; Creem: no |
| App change | Small: endpoints, IDs, one silent re-activation | Small to medium | Larger: a server, webhooks and security to run |
| Risk | Onboarding is reported to be slow; $25 SWIFT payout to Peru | No PayPal | You operate a service; a second provider to watch |

**Recommendation: A, Dodo Payments.** It is the smallest change that works.
- Its license API has the same shape as the current code.
- It can import existing keys.
- It accepts an individual seller in Peru.

Apply to Polar at the same time as a fallback, because onboarding can be slow. Option C is a good choice only if you want licensing to be independent of the payment provider from now on.

## Pricing note

Fixed fees of 40 to 50¢ take 26 to 32% of the $2 Monthly plan at every provider. Decide whether to keep Monthly at $2, raise it, or remove it.

## Steps and dates (option A)

1. **Now (you):**
   - Apply to Dodo Payments, and to Polar as a fallback.
   - Start the Lemon Squeezy data export (customers, orders, license keys).
   - Turn off PayPal for new Lemon Squeezy subscriptions, because PayPal subscriptions cannot migrate.
2. **After approval:**
   - Create the Lifetime, Monthly and Yearly products in Dodo test mode.
   - Set the 3-device activation limit.
   - Create the `LAUNCH10` and `STUDENT8` equivalents.
   - Set the receipt and the redirect to `/thanks/`.
3. **App 3.6.0 (one release, by mid-January 2027):**
   - Switch `LicenseService` to the Dodo endpoints and IDs.
   - Map plans from the Dodo product IDs.
   - On the first validation after the update, re-activate the stored key once without user action, to get a Dodo instance ID. If Dodo does not know the key yet, keep the Lemon Squeezy path only until 2027-03-31.
   - Raise the `license.json` schema version, so every paid user gets a fresh 30-day window.
   - Update `build.ps1` gate, smoke test, `LICENSE.txt`.
   - Bump the version and build an installer (AGENTS.md rule).
4. **Website switch (same day as the release):**
   - Change the checkout links to Dodo and update the coupon pins in the tests and `deploy.ps1`.
   - Update the privacy, refund, EULA, support and thanks text.
   - Deploy.
5. **Close Lemon Squeezy:**
   - Stop Lemon Squeezy sales.
   - Run the final key import into Dodo.
   - Move any card subscriptions through the Lemon Squeezy intake form.
   - Export all data before 2027-03-31.
6. **After 2027-03-31:** release a patch that removes the Lemon Squeezy fallback code.

## Owner decisions (2026-11-17)

- **Option C:** our own license server plus a merchant of record. The merchant is not chosen yet; 5 investigators are researching it in depth.
- **Monthly price:** raise it to $3. Yearly ($9.99) and Lifetime do not change.
- **Launch:** paid sales start only after the move from Lemon Squeezy. So there are no customer sales to migrate. The owner key is the only key.

## Merchant comparison (5 investigators, 2026-11-17)

US card fees for our prices: $10 / $15 / $3 monthly / $9.99 yearly. Payout costs and the receiving bank's fees are extra.

| Merchant | Fees | Individual in Peru | Payout to Peru | PayPal | Our key to the buyer | Main risk |
|---|---|---|---|---|---|---|
| Creem | $0.79 / $0.99 / $0.52 / $0.79 | Yes, but you must be "registered as self-employed" (probably a RUC) | Local bank through Wise. The fee is $7 or 1%, whichever is higher. Paid on the 1st and 15th | No | Mirror Creem's key from the webhook, or show our key on /thanks/ | Young (2024, €7M raised); some reports of risk holds |
| Dodo | $0.80 / $1.00 / $0.54 / $0.85 | Yes, an ID and a selfie are enough; no RUC | $5 per payout, $25 if it goes by USD SWIFT (Peru may be SWIFT only) | Paused now | Best: our server sends our key to Dodo, and Dodo emails it | Many reports of holds at the first payout; young (2023) |
| Freemius | about $1.47 / $1.81 / $1.02 / $1.52 | Yes | Payoneer, Wise, PayPal, or wire; paid about 40 to 70 days after the sale | Yes | Our key can be preset, and Freemius emails it | Highest fees; slow money. Oldest (2014), profitable |
| Polar | $1.00 / $1.25 / $0.65 / $1.00 | Yes, through Stripe Express (no RUC) | Stripe: $2/month + 0.25% + 25¢ | No | Mirror Polar's key from the webhook | Review up to 14 days; reports of sudden offboarding |
| Paddle | $1.00 / $1.25 / $0.65 / $1.00 (under $10: custom rate) | Yes, an ID check | $15 SWIFT, $100 minimum | Yes | No keys; /thanks/ and our own email | Strict review for Windows utilities after a 2025 FTC case |

Our license server talks to the merchant only through one webhook adapter (about 100 lines). We can therefore apply to two merchants and use the one that approves us. Moving to another merchant later is also small.

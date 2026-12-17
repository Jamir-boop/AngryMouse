# rattlepop license server

Cloudflare Worker `rattlepop-license` with a D1 database, for `https://license.rattlepop.click`. The decisions are in [SPEC.md](SPEC.md).

- `src/index.js`: the app API (`/v1/activate`, `/v1/validate`, `/v1/deactivate`) and the merchant-neutral event apply.
- `src/creem.js`: the Creem adapter (`POST /webhooks/creem`): signature check and payload mapping.
- `migrations/`: the D1 schema.
- `scripts/add-manual-license.mjs`: adds the owner key.

## Tests

```sh
npm ci
npm test
```

The tests use `node --test` against the Worker's `fetch` handler, with a real local D1 from wrangler's `getPlatformProxy()` in a temporary folder. They need no Cloudflare account and no network.

## Before a deploy (owner only)

All of these are one-way doors. Do them in this order.

1. `npx wrangler login`.
2. `npx wrangler d1 create rattlepop-license`, then put the printed ID in `database_id` in `wrangler.jsonc`.
3. `npx wrangler d1 migrations apply rattlepop-license --remote`.
4. `npx wrangler secret put CREEM_WEBHOOK_SECRET` (the signing secret from the Creem dashboard, Developers > Webhooks).
5. Set the Creem product IDs in `vars` in `wrangler.jsonc`: `CREEM_PRODUCT_LIFETIME`, `CREEM_PRODUCT_MONTHLY`, `CREEM_PRODUCT_YEARLY`. Each product must issue license keys. A `checkout.completed` for an unknown product, or with no key, answers 500 so that Creem retries it after the fix.
6. The rate limit binding (`RATE_LIMITER`, 30 requests per 60 s per IP) needs no setup. `namespace_id` must be unique in the account.
7. `npx wrangler deploy`. The `custom_domain` route creates the DNS record for `license.rattlepop.click`; the `rattlepop.click` zone must be on the same Cloudflare account.
8. In Creem, add the webhook URL `https://license.rattlepop.click/webhooks/creem`. Creem retries a failed webhook 5 times, the last one after about 6 hours. After a longer outage, resend the failed events from the Creem dashboard (a resend has a new event ID, and the upsert accepts it).
9. Add the owner key: `node scripts/add-manual-license.mjs <KEY> --remote`. Without `--remote` it writes to the local D1.

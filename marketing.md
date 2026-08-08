# rattlepop Marketing Strategy

Last researched: 2026-08-05
Status: strategy approved; shared Broadcast Clarity redesign, `/go/shake/` campaign page, and real 6-second product demo are implemented locally; tracking, deployment, and live checkout remain pending

This document is the marketing source of truth for rattlepop. `plan.md` remains the product and release ledger. Where the old Phase 7 disagrees with this document, this document contains the current marketing decision until the two files are synchronized.

## Decisions

| Area | Decision |
|---|---|
| Primary promise | **Lost it? Shake it. Found.** |
| First paid audience | United States, ages 40-70, all genders, Windows users |
| Audience language | Universal frustration; never mention age, eyesight, disability, or health |
| Paid offer | `$10` lifetime launch offer; `$15` regular lifetime price |
| Paid CTA | Buy lifetime; 14-day trial is secondary |
| Purchase location | External website and Lemon Squeezy checkout only; never inside the app |
| Initial creative | Screen-only demonstration; no voice or founder appearance yet |
| Initial Meta budget | Hard `$100` cap |
| Behavior analytics | Consent-gated Microsoft Clarity |
| Ad attribution | Consent-gated Meta Pixel plus Lemon Squeezy Purchase events |
| Landing experiment | One control page first; no custom A/B framework |

## Executive strategy

rattlepop is not selling mouse technology. It is selling an immediate end to a small, repeated frustration.

The product should be understood within three seconds:

1. The pointer is difficult to find.
2. The user shakes the mouse.
3. The cursor itself becomes large and unmistakable.

The first campaign will sell relief, while the page provides rational proof through custom cursor styles, activation choices, Windows compatibility, price, refund terms, and an honest comparison with free alternatives.

The launch sequence is:

```text
Private beta
    -> organic demonstrations
    -> measured landing-page baseline
    -> $100 Meta creative test
    -> written stop / revise / continue decision
```

Paid advertising does not begin until checkout, installer, activation, refund, support, consent, and Purchase tracking have passed end-to-end tests.

## Market reality

### Primary competitor: Microsoft PowerToys

PowerToys is free and open source. Its Find My Mouse utility now supports left-Ctrl twice, right-Ctrl twice, a custom shortcut, and shaking the mouse. It displays a spotlight around the cursor and dims the surrounding screen.

rattlepop must not claim that Windows lacks shake-to-find or double-Ctrl behavior.

The honest differentiation is:

| PowerToys Find My Mouse | rattlepop |
|---|---|
| Spotlight around the pointer | The cursor itself grows |
| Utility inside a large toolbox | Focused cursor-discovery application |
| Spotlight customization | Role-aware HD cursor collections and themes |
| Shake, Ctrl, or shortcut activation | Shake, Double-Ctrl, or hotkey activation |
| General PowerToys settings | Tunable shake, growth, duration, and per-monitor DPI behavior |

Do not claim rattlepop is faster, lighter, safer, or more accessible than PowerToys without a reproducible comparison.

### Comparable funnels

| Product | Public angle | Useful funnel pattern | What rattlepop should avoid |
|---|---|---|---|
| Waggle My Mouse | Large screens and multi-monitor frustration | Immediate promise, founder story, simple purchase CTA | Its outdated claim that Windows has no comparable feature |
| CursorFlash | Shake to highlight during work and presentations | Simple hero, immediate download, concrete use cases | Competing only on a feature it provides free |
| PointerFocus | Presenters, trainers, and teachers | Trial, one-time purchase, guarantee, objection FAQ | A long feature catalogue before showing the payoff |
| CapyCursor | Clearer presentations and fun cursor skins | Lightweight positioning, founder participation, Product Hunt feedback | Adding unrelated annotation features to chase a broader category |
| Limelight | Make recordings easy to follow | Visual demo, free trial, one-time price, no-subscription message | Copying a presenter-first angle for the initial general audience |
| Cursor Pro 2 | Find and follow the pointer on large screens | Highly polished demonstration video | Spending weeks polishing a video before testing the message |

No active, profitable Meta campaign was verified for this exact niche. Competitor public evidence is stronger for demonstrations, SEO, Product Hunt, community posts, trials, and low one-time prices. Our Meta campaign is therefore an experiment, not a copied formula.

## Audience

### Primary buyer

The primary buyer:

- Uses Windows 10 or 11 regularly.
- Uses a busy desktop, high-resolution display, large monitor, or multiple monitors.
- Occasionally loses the pointer and wants the problem solved immediately.
- Is comfortable paying `$10` for a focused utility that removes recurring friction.
- Values clear installation instructions and predictable behavior more than technical novelty.

Ads Manager may target ages 40-70. Public copy must not say or imply that the viewer is old, has poor vision, has a disability, or has a medical condition.

### Later audiences

Test only after the primary launch produces evidence:

1. Multi-monitor and 4K professionals, ages 25-54.
2. Teachers, trainers, and meeting presenters.
3. Tutorial creators and screen-recording users.
4. People moving between macOS and Windows.
5. Cursor-style and desktop-customization enthusiasts.

Do not mix these audiences into the first `$100` test.

## Positioning and message hierarchy

### Positioning statement

For Windows users who lose the pointer on busy or large screens, rattlepop makes the cursor itself grow when they shake the mouse, using HD styles they choose and activation settings they control.

### Message hierarchy

1. **Relief:** Lost it? Shake it. Found.
2. **Proof:** The cursor itself grows immediately.
3. **Difference:** Choose HD cursor styles instead of dimming the whole screen.
4. **Control:** Shake, Double-Ctrl, or use a hotkey.
5. **Offer:** `$10` lifetime launch access.
6. **Trust:** Windows 10/11, three devices, 14-day refund, clear SmartScreen instructions.

### Approved copy

Headline:

> Lost it? Shake it. Found.

Supporting copy:

> rattlepop makes the cursor itself grow for a moment on Windows—with HD styles you choose.

Primary ad text:

> Mouse pointer vanished into a busy Windows screen? Shake the mouse and rattlepop makes the cursor itself grow. Lifetime launch access: $10.

Primary CTA:

> Get lifetime access — $10

Secondary CTA:

> Try free for 14 days

Trust line:

> Windows 10/11 · Up to 3 devices · 14-day refund

### Prohibited copy

Never use:

- `You are getting older.`
- `Can't see your cursor?`
- `For poor eyesight.`
- `For visually impaired users.`
- `Windows cannot do this.`
- `The lightest or fastest cursor tool.`
- `Guaranteed to improve productivity.`
- Any unverified install count, review, testimonial, or savings claim.

## Offer and funnel

### Pricing

| Plan | Price | Marketing role |
|---|---:|---|
| Monthly | `$2/month` | Flexible fallback; never the paid-ad headline |
| Yearly | `$9.99/year` | Subscription value option |
| Lifetime | `$15` once | Regular anchor price |
| Launch lifetime | `$10` once | Primary paid-acquisition offer |
| Verified student lifetime | `$8` once | Manual support flow; not advertised broadly |

The fixed Lemon Squeezy transaction fee makes the `$2` first monthly payment unsuitable for cold paid acquisition. Meta traffic should lead with the `$10` lifetime offer.

### Funnel

```text
Meta creative
    -> https://rattlepop.click/go/shake/
    -> Get lifetime access — $10
    -> Lemon Squeezy hosted checkout
    -> receipt + license key + Windows download link
    -> install and activate
```

Trial funnel:

```text
Organic page or secondary paid CTA
    -> /download
    -> 14-day trial
    -> Buy rattlepop in the app
    -> default browser opens https://rattlepop.click/#pricing
    -> external Lemon Squeezy checkout
```

There will be no payment form, checkout overlay, stored card data, or embedded browser inside the desktop application.

## Landing-page rebuild options

The user selected a separate Meta campaign route. Option B is now the active direction; the first static control keeps checkout, downloads, and tracking safely gated.

### Option A — Surgical upgrade

**Complexity:** low
**Risk:** low
**Use when:** speed matters more than campaign isolation

Keep the current dark/yellow homepage and:

- Replace the simulated CSS demo with the real 6-9 second video.
- Tighten the hero copy to the approved message.
- Make lifetime `$10` the primary CTA.
- Add the honest PowerToys comparison.
- Move monthly and yearly plans below lifetime.
- Add beta proof and tracking to the existing page.

Advantage: smallest change and one page to maintain.
Disadvantage: the homepage must serve paid visitors, organic visitors, trial users, and existing customers simultaneously.

### Option B — Campaign landing page (selected)

**Complexity:** low-medium
**Risk:** low
**Use when:** Meta attribution and focused conversion matter

Keep the current homepage for organic visitors and add `/go/shake/` using the existing brand, CSS, cursor assets, and legal footer.

The paid page contains only:

1. Approved headline, real demo, `$10` CTA, and trial link.
2. Three-step problem/solution explanation.
3. Four proven differentiators.
4. PowerToys comparison.
5. Cursor collection proof.
6. Lifetime offer and refund reassurance.
7. SmartScreen explanation and focused FAQ.
8. Legal and support links.

The control page uses the owner's clean 6-second real-product recording. It shows the small pointer, the shake interaction, and the enlarged yellow result without audio or simulated product behavior.

Advantage: paid traffic receives one message and one primary action without destabilizing the main site.
Disadvantage: two pages need copy consistency.

### Option C — Full visual rebuild (selected and implemented locally)

**Complexity:** high
**Risk:** high
**Use when:** measured evidence shows the existing brand or layout is the bottleneck

The shared warm-paper, cobalt, and signal-yellow Broadcast Clarity system now covers the homepage, campaign route, pricing, support, download, thanks, 404, and policy pages. It keeps the honest PowerToys comparison, release gates, and one primary lifetime CTA.

Advantage: maximum design freedom.
Disadvantage: expensive, difficult to attribute, and unsupported by current traffic data.

Do not make another full-system redesign before Clarity and campaign data identify a concrete visual or structural failure.

## Recommended paid-page wireframe

### 1. Hero

- Approved headline and supporting copy.
- Real demonstration visible without scrolling.
- Primary lifetime CTA.
- Secondary trial link.
- Windows, device, and refund trust line.

### 2. Immediate proof

Show the sequence `Lost -> Shake -> Found` without additional explanation.

### 3. Why rattlepop

Use four short points:

- The cursor itself grows.
- HD cursor collections.
- Shake, Double-Ctrl, or hotkey.
- Per-monitor DPI and adjustable behavior.

### 4. Honest comparison

Explain when PowerToys is enough and when rattlepop is a better fit. The goal is trust, not attacking a free Microsoft product.

### 5. Offer

Display `$15` crossed out, `$10` once, launch deadline, refund link, and three-device allowance. Monthly and yearly choices remain secondary.

### 6. Installation trust

Show the unsigned SmartScreen process before the download, using the existing walkthrough asset. Do not hide the warning until after purchase.

### 7. FAQ

Answer:

- Why pay when PowerToys is free?
- Does it work on multiple monitors?
- Does it need internet access?
- What happens after the trial?
- How many devices are included?
- Why does Windows show SmartScreen?
- How do refunds work?

## Measurement

### Stack

| Need | Tool |
|---|---|
| Heatmaps and reconstructed sessions | Microsoft Clarity |
| Ad and landing events | Meta Pixel |
| Checkout and Purchase events | Lemon Squeezy Meta integration |
| Hosting and uptime diagnostics | Cloudflare |

Do not build a custom heatmapper. Do not add Google Analytics, Google Tag Manager, a customer-data platform, or a custom attribution backend for launch.

### Consent and privacy

- Clarity and Meta load only after the visitor chooses Allow.
- Choosing No loads neither provider.
- Store the choice in local storage and provide a way to revoke it.
- Use strict Clarity masking.
- Never call Clarity Identify or send email, license key, customer ID, or other custom identifiers.
- Update the privacy policy before tracking is enabled.
- Use the same consent behavior on every public page.

### Events

| Event | Provider | Trigger |
|---|---|---|
| `PageView` | Meta | Measured page load |
| `ViewContent` | Meta | `/go/shake/` viewed |
| `InitiateCheckout` | Meta | Lifetime CTA clicked |
| `Purchase` | Lemon Squeezy / Meta | Successful payment |
| `buy_lifetime_click` | Clarity | Lifetime CTA clicked |
| `trial_click` | Clarity | Trial CTA clicked |
| `checkout_open` | Clarity | Browser leaves for checkout |

Set the Clarity custom tag `landing_variant=shake-v1`. Do not add customer-level tracking.

### UTM convention

```text
utm_source=meta
utm_medium=paid_social
utm_campaign=launch_us_40_70
utm_content=shake_a
```

Use `shake_b` for Creative B. Organic posts use their actual source and `utm_medium=organic_social`.

## Creative plan

### Creative A — relief

| Time | Visual | Overlay |
|---|---|---|
| 0-1s | Busy spreadsheet or desktop; pointer difficult to spot | `Lost it?` |
| 1-3s | Mouse shakes; cursor grows | `Shake it.` |
| 3-6s | Enlarged cursor is obvious | `Found.` |
| 6-8s | Logo and clean price card | `Windows · $10 lifetime launch` |

### Creative B — large-screen context

Use the same recording, timing, landing page, offer, and CTA. Change only the opening visual and hook:

> Big screen. Tiny pointer.

This isolates the hook as the A/B variable.

### Formats

- 4:5 feed version.
- 9:16 Reels/Stories version with text inside safe zones.
- Captions/text overlays; the meaning must not depend on sound.
- Screen-only for the first test.

Founder voice, testimonials, demonstrations by teachers, and on-camera creative belong in the later experiment backlog.

## First Meta campaign

| Setting | Value |
|---|---|
| Objective | Sales |
| Conversion | Purchase |
| Country | United States |
| Age | 40-70 |
| Gender | All |
| Targeting | Broad; no health, disability, or eyesight interests |
| Placements | Advantage+ placements |
| Test type | Meta native A/B, creative only |
| Landing | `/go/shake/` for both arms |
| Allocation | `$50` per creative |
| Total limit | `$100` |
| Duration | Seven days or until both arms spend `$50` |

Do not edit creative, targeting, offer, landing copy, or budget while the test runs.

### Interpretation

`$100` is a smoke-test budget. It can identify obvious creative, landing, checkout, or tracking failures. It cannot prove long-term profitability or produce a statistically reliable landing-page winner.

| Signal | Interpretation |
|---|---|
| Link CTR below `0.8%` after `2,000` impressions | Weak creative or hook |
| Link CTR at least `1.5%` | Promising creative signal |
| Buy click rate below `5%` after `100` qualified landing views | Landing or offer friction |
| At least five checkout starts and no purchase | Checkout, trust, or pricing friction |
| No purchase after `$100` | Stop all paid spend |
| CPA at most `$5` | Strong commercial signal |
| CPA `$5-$8.50` | Marginal; review refunds and support costs |
| CPA above `$8.50` | Unsustainable at the `$10` offer |

Results below the required sample are recorded as inconclusive, not as winners.

## Landing A/B policy

Do not build or run a landing-page A/B test during the first Meta creative test.

After a baseline exists:

1. Define one hypothesis from Clarity or funnel data.
2. Change one element only.
3. Keep creative, audience, price, and checkout constant.
4. Use a second static campaign route rather than custom split-testing infrastructure.
5. Calculate the required sample from the observed baseline before spending.
6. Record the result even when inconclusive.

Candidate experiments, in order:

1. Relief headline versus big-screen headline.
2. Demo-first versus copy-first hero.
3. `$10` buy CTA versus trial-first CTA.
4. PowerToys comparison above versus below pricing.
5. SmartScreen explanation before versus after pricing.

## Organic launch

### Required assets

- One real 6-9 second product demonstration.
- Two opening-hook variants.
- One cursor-collection comparison image.
- One honest PowerToys comparison graphic.
- One SmartScreen walkthrough.
- Two real beta testimonials with explicit permission.
- One founder launch post explaining the frustration and solution.

### Channels

1. Product Hunt.
2. YouTube Shorts.
3. Facebook Reels.
4. Suitable Windows and software communities after checking current promotion rules.
5. A short comparison/help article for people searching how to find a lost Windows cursor.

Reuse the same demonstration rather than producing unique media for every channel.

### Deferred channels

Do not start these at launch:

- Affiliate program.
- Newsletter or lead magnet.
- Influencer sponsorships.
- Google Search ads.
- TikTok paid ads.
- Retargeting campaign.
- Referral system.

Add one only when existing funnel data shows why it is needed.

## Weekly scorecard

Record one row per week:

| Week | Source | Spend | Impressions | Link CTR | Landing views | Buy clicks | Checkouts | Purchases | CPA | Refunds | Support issues | Decision |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|

Also review:

- Clarity scroll depth to proof, pricing, and FAQ.
- Dead and rage clicks.
- Device and traffic-source differences.
- SmartScreen complaints.
- Trial-to-purchase behavior when available.
- The exact support questions blocking purchase or activation.

Do not optimize for impressions, likes, or cheap clicks when purchases and successful activations are the business outcome.

## Pre-launch marketing checklist

- [x] Choose a landing rebuild option: Option B, `/go/shake/`.
- [x] Record and publish the real product demonstration.
- [ ] Recruit five to ten beta users.
- [ ] Collect only real, permissioned testimonials.
- [ ] Complete Lemon Squeezy approval and live variants.
- [ ] Complete a live test purchase, refund, and deactivation.
- [ ] Publish the verified installer and SmartScreen walkthrough.
- [ ] Create the Meta dataset/Pixel.
- [ ] Configure the same Pixel in Lemon Squeezy.
- [ ] Create the Clarity project.
- [ ] Update privacy wording for Clarity and Meta.
- [ ] Verify consent acceptance and rejection.
- [ ] Verify PageView, ViewContent, InitiateCheckout, and Purchase.
- [ ] Verify the paid landing at mobile, tablet, and desktop widths.
- [ ] Run the organic launch before paid traffic.
- [ ] Fund no more than the approved `$100` Meta test.

## Sources

- Microsoft PowerToys: <https://learn.microsoft.com/en-us/windows/powertoys/>
- PowerToys Mouse Utilities: <https://learn.microsoft.com/en-us/windows/powertoys/mouse-utilities>
- Waggle My Mouse: <https://wagglemymouse.com/>
- CursorFlash: <https://cursorflash.com/en.html>
- PointerFocus: <https://www.pointerfocus.com/buy.html>
- CapyCursor: <https://www.producthunt.com/products/capycursor>
- Cursor Pro 2: <https://www.producthunt.com/products/cursor-pro-2>
- Limelight: <https://www.producthunt.com/products/limelight-4>
- Microsoft Clarity pricing: <https://clarity.microsoft.com/pricing>
- Clarity client API: <https://learn.microsoft.com/en-us/clarity/setup-and-installation/clarity-api>
- Clarity Consent API V2: <https://learn.microsoft.com/en-us/clarity/setup-and-installation/clarity-consent-api-v2>
- Lemon Squeezy analytics: <https://docs.lemonsqueezy.com/help/online-store/analytics>
- Lemon Squeezy fees: <https://docs.lemonsqueezy.com/help/getting-started/fees>
- Meta Ads Manager campaign creation: <https://www.facebook.com/help/messenger-app/621956575422138/>
- Meta Advantage+ placements: <https://www.facebook.com/business/ads/meta-advantage-plus/placements>
- Meta Advertising Standards: <https://www.facebook.com/policies/ads/>
- Cloudflare Web Analytics FAQ: <https://developers.cloudflare.com/web-analytics/faq/>
- WordStream 2025 Facebook benchmarks: <https://www.wordstream.com/blog/facebook-ads-benchmarks-2025>

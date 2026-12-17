# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Stack

Framework-free static HTML, CSS, and minimal JavaScript, tested with Node's built-in test runner and deployed to Cloudflare Pages through the existing Wrangler script.

## Users

- The organic homepage serves Windows users broadly, especially people working on busy, high-resolution, large, or multi-monitor screens who occasionally lose the pointer.
- The first paid Meta audience is United States adults ages 40–70, all genders, using Windows. Public copy must describe universal cursor frustration and must not mention or imply age, eyesight, disability, or health.

## Product Purpose

rattlepop ends the recurring interruption of searching for a mouse pointer. When the user shakes the mouse, uses a hotkey, or taps Ctrl twice, the cursor itself grows temporarily so it is immediately visible and the user can continue working.

Success means a first-time visitor understands the problem, sees the cursor transformation, trusts the installer and offer, and can choose the purchase or trial path without confusion.

## Positioning

Unlike spotlight-based cursor finders, rattlepop enlarges the cursor itself using role-aware HD cursor collections the user chooses. It is a focused Windows cursor utility rather than a broad toolbox.

## Operating Context

- Windows 10 and 11 desktops and laptops.
- Busy applications, high-resolution displays, large monitors, and multi-monitor setups.
- Visitors may compare rattlepop with Microsoft PowerToys Find My Mouse.
- Early unsigned installers can trigger Windows SmartScreen and require transparent instructions.
- Purchase and license delivery occur through external Lemon Squeezy checkout; the app never embeds payment collection.

## Capabilities and Constraints

- Activation methods: mouse shake, configurable hotkey, and Double-Ctrl.
- Four product-owned cursor collections: Standard, Standard Black, Classic Adwaita, and Adwaita Yellow.
- Adjustable cursor size, shake sensitivity, growth speed, visible duration, theme, and per-monitor DPI behavior.
- Fourteen-day full trial; no card or email required for the trial.
- Pricing: `$2/month`, `$9.99/year`, `$15` lifetime, `$10` lifetime launch offer, and `$8` verified-student lifetime.
- Paid licenses support up to three activated installations.
- English is the only launch language.
- Checkout, installer download, `version.json`, and Meta Pixel remain disabled until their production release gates pass.
- The desktop app has no analytics or telemetry SDK. Optional website measurement remains consent-gated.
- No fabricated customer counts, testimonials, benchmarks, performance claims, or accessibility claims.

## Brand Commitments

- Preserve the lowercase `rattlepop` name and current cursor mark.
- The visual system, palette, typography, composition, and color usage may be completely replaced.
- Use a warm, plainspoken product voice without a founder persona.
- Avoid corporate and anonymous SaaS language, toy-like presentation, and medical or age-targeted framing.
- Commercial pages lead with the `$10` lifetime purchase; the trial is secondary.

## Evidence on Hand

- Original application icon and four cursor collections in the repository.
- A clean 6-second real-product recording showing the small pointer become the enlarged Adwaita Yellow cursor on a neutral workspace.
- Complete verified product, pricing, installation, support, privacy, refund, and EULA copy.
- No permissioned testimonial, customer count, or public review is available yet. These must not be simulated as customer evidence.

## Product Principles

1. Demonstrate the cursor transformation before explaining features.
2. Sell relief from a repeated interruption, not mouse technology.
3. Earn trust through plain facts, real product imagery, honest comparison, installation transparency, and visible support.
4. Keep the purchase path focused while preserving a low-risk trial.
5. Prefer a small, fast, static website over custom infrastructure.

## Accessibility & Inclusion

- Use clear hierarchy, high contrast, readable body sizes, visible keyboard focus, and at least 44px interactive targets.
- Do not use copy that infers a visitor's age, health, eyesight, or disability.
- The signature cursor demonstration plays once, muted and non-looping, and leaves a useful final frame. Under reduced motion it does not autoplay: it shows its poster and native controls (user decision 2026-11-17). All other optional motion respects reduced-motion.

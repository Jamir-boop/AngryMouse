---
name: rattlepop
description: A warm broadcast-style system that makes the cursor transformation the main event.
colors:
  warm-paper: "#f2f0e8"
  warm-paper-raised: "#fffdf6"
  near-black: "#171717"
  muted-ink: "#5c5b56"
  broadcast-cobalt: "#1246a0"
  broadcast-cobalt-deep: "#082e75"
  signal-yellow: "#ffd400"
  alert-coral: "#d94a36"
  warm-rule: "#c8c5ba"
  white: "#ffffff"
typography:
  display:
    fontFamily: "Barlow Condensed, Bahnschrift, Segoe UI, sans-serif"
    fontSize: "clamp(3rem, 6vw, 5.35rem)"
    fontWeight: 800
    lineHeight: 0.92
    letterSpacing: "-0.025em"
  headline:
    fontFamily: "Barlow Condensed, Bahnschrift, Segoe UI, sans-serif"
    fontSize: "clamp(2.4rem, 5vw, 4.75rem)"
    fontWeight: 800
    lineHeight: 0.98
    letterSpacing: "-0.025em"
  title:
    fontFamily: "Barlow Condensed, Bahnschrift, Segoe UI, sans-serif"
    fontSize: "1.35rem"
    fontWeight: 800
    lineHeight: 1.2
    letterSpacing: "-0.025em"
  body:
    fontFamily: "Segoe UI Variable Text, Segoe UI, sans-serif"
    fontSize: "17px"
    fontWeight: 400
    lineHeight: 1.6
  label:
    fontFamily: "Barlow Condensed, Bahnschrift, Segoe UI, sans-serif"
    fontSize: "0.86rem"
    fontWeight: 800
    lineHeight: 1.2
    letterSpacing: "0.04em"
rounded:
  brand: "8px"
  control: "12px"
  floating: "14px"
  round: "50%"
spacing:
  xs: "8px"
  sm: "12px"
  md: "16px"
  lg: "24px"
  xl: "30px"
  section-gap: "56px"
  layout-gap: "72px"
  section-y: "80px"
components:
  button-primary:
    backgroundColor: "{colors.signal-yellow}"
    textColor: "{colors.near-black}"
    typography: "{typography.body}"
    rounded: "{rounded.control}"
    padding: "0 22px"
    height: "50px"
  button-blue:
    backgroundColor: "{colors.broadcast-cobalt}"
    textColor: "{colors.white}"
    typography: "{typography.body}"
    rounded: "{rounded.control}"
    padding: "0 22px"
    height: "50px"
  button-quiet:
    backgroundColor: "transparent"
    textColor: "currentColor"
    typography: "{typography.body}"
    rounded: "{rounded.control}"
    padding: "0 22px"
    height: "50px"
  hero-lower-third:
    backgroundColor: "{colors.broadcast-cobalt}"
    textColor: "{colors.white}"
    rounded: "0"
    padding: "clamp(24px, 4vw, 46px)"
    width: "min(690px, calc(100% - 36px))"
  status-box:
    backgroundColor: "{colors.broadcast-cobalt}"
    textColor: "{colors.white}"
    rounded: "0"
    padding: "30px"
---

# Design System: rattlepop

## Overview

**Creative North Star: "Broadcast Clarity"**

rattlepop treats finding the pointer like a small live event: the screen is the stage, the cursor transformation is the proof, and a compact cobalt lower third delivers the promise and action. Warm paper keeps the system human, while signal yellow and thin registration marks make key moments feel deliberately cued rather than decorated.

The system is direct, sturdy, and plainspoken. It avoids anonymous SaaS polish, card-heavy feature grids, medical framing, and manufactured social proof. Product imagery must show the real Windows app or real cursor behavior; diagrams may explain behavior but must never impersonate customer evidence.

**Key Characteristics:**

- Real Windows product proof dominates the first viewport.
- Cobalt broadcast panels carry decisive information and offers.
- Signal yellow is reserved for the primary action and cue geometry.
- Warm paper, fine rules, and editorial spacing keep long pages calm.
- Condensed display type delivers impact; readable Segoe UI carries explanation.

## Colors

The palette combines warm editorial neutrals with a broadcast-blue field and a single high-visibility yellow cue.

### Primary

- **Broadcast Cobalt** (`#1246a0`): hero lower thirds, featured price rows, status panels, primary navigation actions, and proof icons.
- **Deep Broadcast Cobalt** (`#082e75`): hover state for cobalt actions.

### Secondary

- **Signal Yellow** (`#ffd400`): the commercial primary action, cursor cues, lower-third corner marks, and the closing price field. Its scarcity gives it meaning.
- **Alert Coral** (`#d94a36`): keyboard focus outline only; it is not a decorative accent. Inside cobalt and near-black panels the focus outline turns white.

### Neutral

- **Warm Paper** (`#f2f0e8`): default page background.
- **Raised Warm Paper** (`#fffdf6`): proof strips, consent surfaces, and other subtly lifted neutral regions.
- **Near Black** (`#171717`): primary text, rules, and dark trust panels.
- **Muted Ink** (`#5c5b56`): supporting copy.
- **Warm Rule** (`#c8c5ba`): dividers and structural borders.
- **White** (`#ffffff`): text on cobalt and near-black surfaces.

**The Signal Rule.** Yellow marks the next action or a deliberate cue. Do not spread it across ordinary decoration.

## Typography

**Display Font:** Barlow Condensed ExtraBold (800), self-hosted as one preloaded WOFF2 file, with Bahnschrift and Segoe UI fallbacks. The WOFF2 is a subset of the TTF, made from `website/public-site/` with `python3 -m fontTools.subset fonts/BarlowCondensed-ExtraBold.ttf --unicodes='U+0020-007E,U+00A0-00FF,U+2013,U+2014,U+2018,U+2019,U+201C,U+201D,U+2022,U+2026,U+20AC,U+2122' --layout-features='*' --flavor=woff2 --output-file=fonts/BarlowCondensed-ExtraBold.woff2`. Run it again if the site adds a character outside that set.
**Body Font:** Segoe UI Variable Text with Segoe UI fallback

**Character:** The compressed display face reads like a clear broadcast title: bold, compact, and recognizable. Segoe UI keeps product details and legal text familiar to Windows users.

### Hierarchy

- **Display** (800, `clamp(3rem, 6vw, 5.35rem)`, `0.92`): hero promises and major page titles.
- **Headline** (800, `clamp(2.4rem, 5vw, 4.75rem)`, `0.98`): section openings and decisive status statements.
- **Title** (800, `1.35rem`, `1.2`): feature names, FAQ prompts, and compact content headings.
- **Body** (400, `17px`, `1.6`): explanations, policies, and product details; keep prose near `70ch`.
- **Label** (800, `0.86rem`, `0.04em`, uppercase where used): table headings and compact metadata.

**The Two-Voice Rule.** Use Barlow Condensed for promises, labels, and navigation emphasis; use Segoe UI for everything a visitor must read carefully.

## Layout

The primary content width is `1240px` with a `24px` gutter on desktop and `16px` on small screens. The hero and closing cue may expand to `1380px` to create a broadcast stage beyond the main editorial column. Standard and campaign sections use `80px` vertical padding and a `72px` layout gap; below `650px` sections use `56px`. The section directly before the closing cue drops its bottom rule.

Desktop sections favor explicit grids: editorial split headings, three-beat sequences, list-like feature rows, and horizontal price programs. Rules connect related content instead of wrapping every item in a card. At `900px` the hero becomes a vertical sequence: the full, uncropped 16:9 demo first and the lower third below it, so the panel never covers the enlarged cursor, and complex split grids collapse. A phone-only line below `900px` lets visitors email themselves the download link for their Windows PC. At `650px`, actions become full-width, proof items stack, the comparison table fits the screen without horizontal scroll, and the four-cursor rack becomes a two-by-two grid. A list does not draw its own last rule above a section rule.

## Elevation & Depth

The system is flat by default. Depth comes from full-bleed tonal fields, one-pixel rules, and overlap between the live product stage and its lower third. Only genuinely floating elements receive shadows: the lower third uses `0 26px 55px rgb(0 0 0 / .28)` and consent uses `0 20px 55px rgb(0 0 0 / .2)`.

**The Flat-By-Default Rule.** If a surface does not physically overlap content, separate it with color or a rule instead of a shadow.

## Shapes

Most content geometry is square and editorial. The hero plate is square like the other plates. Buttons use a restrained `12px` radius, the brand image uses `8px`, and consent uses `14px`. Circular geometry is reserved for numbered process markers. Thin corner brackets and registration marks frame broadcast moments without becoming a general border style.

## Components

### Buttons

- **Shape:** compact rounded rectangle (`12px`) with a `50px` minimum height and `22px` horizontal padding.
- **Primary:** signal yellow with near-black text; this is the purchase action.
- **Blue:** broadcast cobalt with white text; use for product access and supporting primary navigation actions.
- **Quiet:** transparent with a current-color border; use for the trial or secondary path.
- **Hover / Focus:** lift `2px` over `180ms ease-out`; deepen the blue or lighten the yellow. Use the global `3px` coral focus outline with a `4px` offset; inside cobalt and near-black panels the outline is white. Remove transition under reduced motion.

### Cards / Containers

- **Editorial groups:** use a top rule and row dividers, not individual cards.
- **Broadcast panels:** square cobalt or near-black fields with generous padding and white copy.
- **Proof strip:** raised paper in three equal columns with one-pixel separators and centered inline SVG icons.
- **Cursor rack:** cobalt four-column field with white separators; cursor images remain the primary visual.

### Navigation

The navigation is a `76px`-minimum horizontal bar with a fine bottom rule. The lowercase brand and cursor mark anchor the left; compact text links and one cobalt action sit on the right. Hide nonessential links below `900px`; keep the cobalt action at every width. Inner pages share one compact header: brand, Support, and the cobalt action. Every page, including 404, shares one footer (Download, Support, Refunds, Privacy, EULA) labeled "Site", with `aria-current="page"` on the current page. Text links in the header and footer have at least `24px` tap height.

### Hero Lower Third

This is the signature component. Position a cobalt panel over the lower-right area of real product proof, cap it near `690px`, and pair a short display promise with one yellow purchase action and one quiet trial action. Yellow corner brackets make the field feel cued. Below `900px`, place the panel directly below the uncropped media instead of overlapping it.

### Pricing Program

Pricing is a ruled list, not a card grid. Align plan, price, explanation, and action in one row. The active offer becomes a full cobalt row; its button turns signal yellow. Monthly and Yearly rows show prices without a button; one line under the rows says they are chosen at checkout and links to the same checkout. The Lifetime row comes first. On mobile, each row becomes a compact vertical stack.

## Do's and Don'ts

### Do:

- **Do** demonstrate the real cursor transformation before explaining features.
- **Do** use warm paper and rules for long-form rhythm, with cobalt reserved for decisive panels.
- **Do** keep yellow concentrated on the commercial action and broadcast cue marks.
- **Do** show the real rattlepop UI and honest Windows installation constraints.
- **Do** preserve visible focus, readable body text, and at least `44px` interactive targets.

### Don't:

- **Don't** build generic SaaS card walls, glassmorphism, gradients, or decorative dashboard chrome.
- **Don't** imply age, eyesight, disability, health, customer counts, or unverified performance.
- **Don't** fake testimonials, reviews, customer screenshots, or product behavior.
- **Don't** use yellow as a broad background or a second body-text color.
- **Don't** add optional motion beyond the one-shot product demonstration without respecting reduced-motion preferences. Under reduced motion, `hero-demo.js` shows the demonstration's poster and the native video controls instead of autoplay.

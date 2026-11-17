import assert from "node:assert/strict";
import { readdir, readFile } from "node:fs/promises";
import { existsSync } from "node:fs";
import { createHash } from "node:crypto";
import path from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

const site = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../public-site");
const routes = ["", "download", "eula", "go/shake", "privacy", "refund", "support", "thanks"];

test("publishes every required route and offer", async () => {
  for (const route of routes) assert.equal(existsSync(path.join(site, route, "index.html")), true, `Missing /${route}`);
  const home = await readFile(path.join(site, "index.html"), "utf8");
  for (const text of ["Lost your mouse pointer?", "$2", "$9.99", "$15", "$10", "$8", "14 days", "No card or email required"]) assert.match(home, new RegExp(text.replace(/[.*+?^${}()|[\]\\]/g, "\\$&")));
  assert.doesNotMatch(home, /codex-preview|Your site is taking shape|react-loading-skeleton/i);
});

test("publishes the configured release and keeps Meta Pixel disabled", async () => {
  const files = await walk(site);
  const manifest = JSON.parse(await readFile(path.join(site, "version.json"), "utf8"));
  assert.match(manifest.version, /^\d+\.\d+\.\d+$/);
  assert.match(manifest.sha256, /^[0-9a-f]{64}$/);
  assert.equal(existsSync(path.join(site, "download/rattlepop-setup.exe")), true);
  assert.equal(existsSync(path.join(site, `download/rattlepop-setup-${manifest.version}.exe`)), true);
  assert.equal(existsSync(path.join(site, `download/rattlepop-setup-${manifest.version}.exe.sha256`)), true);
  const download = await readFile(path.join(site, "download/index.html"), "utf8");
  assert.match(download, new RegExp(`rattlepop ${manifest.version.replaceAll(".", "\\.")}`, "i"));
  assert.match(download, new RegExp(`href="/download/rattlepop-setup\\.exe\\?version=${manifest.version.replaceAll(".", "\\.")}"`, "i"));
  assert.doesNotMatch(download, /almost ready/i);
  const home = await readFile(path.join(site, "index.html"), "utf8");
  assert.match(home, /data-meta-pixel-id=""/);
  assert.match(home, /https:\/\/shop\.rattlepop\.click\/checkout\/buy\/6cd71ba4-7dbe-4305-bc9e-3b5633788184\?checkout%5Bdiscount_code%5D=LAUNCH10/);
  assert.equal(files.some((file) => file.endsWith(`rattlepop-setup-${manifest.version}.exe`)), true);
  const stableInstaller = await readFile(path.join(site, "download/rattlepop-setup.exe"));
  const versionedInstaller = await readFile(path.join(site, `download/rattlepop-setup-${manifest.version}.exe`));
  assert.equal(createHash("sha256").update(stableInstaller).digest("hex"), manifest.sha256);
  assert.equal(createHash("sha256").update(versionedInstaller).digest("hex"), manifest.sha256);
});

test("publishes the live Meta campaign control", async () => {
  const campaign = await readFile(path.join(site, "go/shake/index.html"), "utf8");
  assert.match(campaign, /Lost(?: |&nbsp;)it\?/);
  assert.match(campaign, /Shake(?: |&nbsp;)it\./);
  assert.match(campaign, /Found\./);
  assert.match(campaign, /\$10/);
  assert.match(campaign, /PowerToys/);
  assert.match(campaign, /Try free for 14 days/);
  assert.match(campaign, /name="robots" content="noindex,follow"/);
  assert.match(campaign, /data-meta-pixel-id=""/);
  assert.match(campaign, /href="\/download\/"/);
  assert.match(campaign, /checkout\/buy\/6cd71ba4-7dbe-4305-bc9e-3b5633788184\?checkout%5Bdiscount_code%5D=LAUNCH10/);
  assert.match(campaign, /src="\/media\/rattlepop-find-demo\.mp4"/);
});

test("ships real Cursor and Laser product proof", async () => {
  const home = await readFile(path.join(site, "index.html"), "utf8");
  assert.match(home, /Find it\. Then point it out\./);
  assert.match(home, /Leave a fading trail\./);
  assert.match(home, /src="\/media\/rattlepop-laser-settings\.webp"/);
  const campaign = await readFile(path.join(site, "go/shake/index.html"), "utf8");
  assert.match(campaign, /<video[^>]+autoplay[^>]+muted[^>]+playsinline/);
  assert.doesNotMatch(campaign, /<video[^>]+loop/);
  for (const page of [home, campaign]) assert.match(page, /<script src="\/hero-demo\.js" defer><\/script>/);
  assert.match(await readFile(path.join(site, "hero-demo.js"), "utf8"), /prefers-reduced-motion: reduce/);
  assert.equal(existsSync(path.join(site, "media/rattlepop-find-demo.mp4")), true);
  assert.equal(existsSync(path.join(site, "media/rattlepop-find-demo-poster.webp")), true);
  assert.equal(existsSync(path.join(site, "media/rattlepop-laser-settings.webp")), true);
});

test("publishes consistent legal and privacy terms", async () => {
  const home = await readFile(path.join(site, "index.html"), "utf8");
  for (const route of ["eula", "privacy", "refund", "support"]) assert.match(home, new RegExp(`href="/${route}/"`));

  const eula = await readFile(path.join(site, "eula/index.html"), "utf8");
  assert.match(eula, /up to three devices/i);
  assert.match(eula, /future rattlepop versions that Licensor actually releases/i);

  const privacy = await readFile(path.join(site, "privacy/index.html"), "utf8");
  assert.match(privacy, /random persistent installation identifier/i);
  assert.match(privacy, /not a hardware fingerprint/i);
  assert.doesNotMatch(privacy, /hashed installation identifier/i);

  const refund = await readFile(path.join(site, "refund/index.html"), "utf8");
  assert.match(refund, /14 calendar days of any initial purchase or subscription renewal charge/i);

  for (const file of await walk(site)) {
    if (!file.endsWith(".html")) continue;
    assert.doesNotMatch(await readFile(file, "utf8"), /\{[a-z_]+\}/, `Unresolved placeholder in ${file}`);
  }
});

test("keeps the pricing anchor that the app opens", async () => {
  assert.match(await readFile(path.join(site, "index.html"), "utf8"), /id="pricing"/);
});

test("references only the optimized logo and WOFF2 font", async () => {
  for (const file of await walk(site)) {
    if (!/\.(?:html|css)$/.test(file)) continue;
    assert.doesNotMatch(await readFile(file, "utf8"), /rattlepop\.png|\.ttf\b/, `Old logo or TTF font in ${file}`);
  }
  assert.equal(existsSync(path.join(site, "rattlepop-mark.png")), true);
  assert.equal(existsSync(path.join(site, "fonts/BarlowCondensed-ExtraBold.woff2")), true);
});

test("resolves local page and asset links", async () => {
  for (const route of routes) {
    const html = await readFile(path.join(site, route, "index.html"), "utf8");
    for (const [, href] of html.matchAll(/(?:href|src)="([^"#]+)"/g)) {
      if (/^(?:https?:|mailto:)/.test(href)) continue;
      const clean = href.split("?")[0];
      const target = clean === "/" ? path.join(site, "index.html") : path.join(site, clean.replace(/^\//, ""));
      assert.equal(existsSync(target) || existsSync(path.join(target, "index.html")), true, `${href} from /${route}`);
    }
  }
});

test("uses final slash URLs for SEO signals", async () => {
  const sitemap = await readFile(path.join(site, "sitemap.xml"), "utf8");
  const indexableRoutes = ["eula", "privacy", "refund", "support"];

  for (const route of indexableRoutes) {
    const url = `https://rattlepop.click/${route}/`;
    const html = await readFile(path.join(site, route, "index.html"), "utf8");
    assert.match(html, new RegExp(`<link rel="canonical" href="${url}">`));
    assert.match(sitemap, new RegExp(`<loc>${url}</loc>`));
  }

  const download = await readFile(path.join(site, "download/index.html"), "utf8");
  assert.match(download, /name="robots" content="noindex,follow"/);
  assert.match(download, /rel="canonical" href="https:\/\/rattlepop\.click\/download\/"/);
  assert.doesNotMatch(sitemap, /\/download\/?</);

  for (const file of await walk(site)) {
    if (!file.endsWith(".html")) continue;
    assert.doesNotMatch(await readFile(file, "utf8"), /href="\/(?:download|eula|privacy|refund|support)"/);
  }
});

test("uses the same shared blocks on home and campaign pages", async () => {
  const home = await readFile(path.join(site, "index.html"), "utf8");
  const campaign = await readFile(path.join(site, "go/shake/index.html"), "utf8");
  const blocks = [/<p class="lede">[\s\S]*?<\/p>/, /<p class="hero-note">[\s\S]*?<\/p>/, /<div class="proof-strip"[\s\S]*?<\/div>/, /<section class="section" id="how">[\s\S]*?<\/section>/, /<section class="section" id="faq">[\s\S]*?<\/section>/, /<section class="section" id="compare">[\s\S]*?<\/section>/, /<article class="price-row featured">[\s\S]*?<\/article>/, /<section class="section">\s*<div class="install-note">[\s\S]*?<\/section>/];
  assert.equal(blocks.length, 8);
  for (const block of blocks) {
    const pick = (html) => html.match(block)?.[0].replace(/>\s+</g, "><");
    assert.ok(pick(home), `Missing ${block} on home`);
    assert.equal(pick(campaign), pick(home), `${block} differs`);
  }
});

async function walk(directory) {
  const entries = await readdir(directory, { withFileTypes: true });
  const nested = await Promise.all(entries.map((entry) => entry.isDirectory() ? walk(path.join(directory, entry.name)) : path.join(directory, entry.name)));
  return nested.flat();
}

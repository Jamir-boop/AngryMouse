import assert from "node:assert/strict";
import { readdir, readFile } from "node:fs/promises";
import { existsSync } from "node:fs";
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

test("keeps checkout, downloads, updates, and Meta Pixel gated", async () => {
  const files = await walk(site);
  assert.equal(files.some((file) => file.endsWith(".exe")), false);
  assert.equal(files.some((file) => path.basename(file).toLowerCase() === "version.json"), false);
  const download = await readFile(path.join(site, "download/index.html"), "utf8");
  assert.match(download, /almost ready/i);
  assert.match(download, /rattlepop 3\.3\.5/i);
  assert.match(download, /approved the store/i);
  assert.match(download, /production licensing is verified/i);
  assert.doesNotMatch(download, /after Lemon Squeezy approves/i);
  const home = await readFile(path.join(site, "index.html"), "utf8");
  assert.match(home, /data-meta-pixel-id=""/);
  assert.doesNotMatch(home, /checkout\.lemonsqueezy\.com|\.exe(?:["?])/i);
});

test("publishes the gated Meta campaign control", async () => {
  const campaign = await readFile(path.join(site, "go/shake/index.html"), "utf8");
  assert.match(campaign, /Lost it\?/);
  assert.match(campaign, /Shake it\./);
  assert.match(campaign, /Found\./);
  assert.match(campaign, /\$10/);
  assert.match(campaign, /PowerToys/);
  assert.match(campaign, /Try free for 14 days/);
  assert.match(campaign, /name="robots" content="noindex,follow"/);
  assert.match(campaign, /data-meta-pixel-id=""/);
  assert.match(campaign, /href="\/download"/);
  assert.match(campaign, /src="\/media\/rattlepop-find-demo\.mp4"/);
  assert.doesNotMatch(campaign, /checkout\.lemonsqueezy\.com|\.exe(?:["?])/i);
});

test("ships real Cursor and Laser product proof", async () => {
  const home = await readFile(path.join(site, "index.html"), "utf8");
  assert.match(home, /Find it\. Then point it out\./);
  assert.match(home, /Leave a fading trail\./);
  assert.match(home, /src="\/media\/rattlepop-laser-settings\.webp"/);
  const campaign = await readFile(path.join(site, "go/shake/index.html"), "utf8");
  assert.match(campaign, /<video[^>]+autoplay[^>]+muted[^>]+playsinline/);
  assert.doesNotMatch(campaign, /<video[^>]+loop/);
  assert.equal(existsSync(path.join(site, "media/rattlepop-find-demo.mp4")), true);
  assert.equal(existsSync(path.join(site, "media/rattlepop-find-demo-poster.webp")), true);
  assert.equal(existsSync(path.join(site, "media/rattlepop-laser-settings.webp")), true);
});

test("publishes consistent legal and privacy terms", async () => {
  const home = await readFile(path.join(site, "index.html"), "utf8");
  for (const route of ["eula", "privacy", "refund", "support"]) assert.match(home, new RegExp(`href="/${route}"`));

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

async function walk(directory) {
  const entries = await readdir(directory, { withFileTypes: true });
  const nested = await Promise.all(entries.map((entry) => entry.isDirectory() ? walk(path.join(directory, entry.name)) : path.join(directory, entry.name)));
  return nested.flat();
}

import assert from "node:assert/strict";
import { readdir, readFile } from "node:fs/promises";
import { existsSync, statSync } from "node:fs";
import path from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

const site = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../public-site");
const routes = ["", "download", "go/shake", "privacy", "support"];
const repo = "https://github.com/Jamir-boop/AngryMouse";
const installerUrl = `${repo}/releases/latest/download/AngryMouse-setup.exe`;
const manifestUrl = `${repo}/releases/latest/download/version.json`;

test("publishes every route as a free, open-source product", async () => {
  for (const route of routes) assert.equal(existsSync(path.join(site, route, "index.html")), true, `Missing /${route}`);
  for (const route of ["eula", "refund", "thanks"]) assert.equal(existsSync(path.join(site, route)), false, `Stale /${route}`);
  const home = await readFile(path.join(site, "index.html"), "utf8");
  for (const text of ["Lost your mouse pointer?", "Free and open source", "MIT license", `href="${repo}"`]) assert.ok(home.includes(text), text);
  assert.doesNotMatch(home, /codex-preview|Your site is taking shape|react-loading-skeleton/i);
  for (const file of await walk(site)) {
    if (!/\.(?:html|js|css|txt|xml|json)$/.test(file) || file.includes("/fonts/")) continue;
    const text = await readFile(file, "utf8");
    assert.doesNotMatch(text, /\$\d/, `Price in ${file}`);
    assert.doesNotMatch(text, /trial|checkout|lemon ?squeezy|creem|LAUNCH10|refund|eula|license key|student|subscription|support@|\.click\b/i, `Paid-product wording in ${file}`);
    assert.doesNotMatch(text, /href="[^"]*\b(?:eula|refund|thanks)\/?"/, `Removed page link in ${file}`);
  }
  assert.equal(existsSync(path.join(site, "version.json")), false);
  assert.equal((await walk(site)).some((file) => /\.(?:exe|sha256)$/.test(file)), false);
});

test("downloads the installer from the latest GitHub release and keeps Meta Pixel disabled", async () => {
  const home = await readFile(path.join(site, "index.html"), "utf8");
  const download = await readFile(path.join(site, "download/index.html"), "utf8");
  for (const page of [home, download]) assert.ok(page.includes(`href="${installerUrl}"`));
  assert.match(download, /<h1>Download AngryMouse<\/h1>/);
  assert.ok(download.includes(`href="${manifestUrl}"`));
  assert.match(download, /<code>Get-FileHash<\/code> <code>AngryMouse-setup\.exe<\/code>/);
  assert.match(download, /<strong>AngryMouse-setup\.exe<\/strong>/);
  assert.match(home, /data-meta-pixel-id=""/);
});

test("publishes the live Meta campaign control", async () => {
  const campaign = await readFile(path.join(site, "go/shake/index.html"), "utf8");
  assert.match(campaign, /Lost(?: |&nbsp;)it\?/);
  assert.match(campaign, /Shake(?: |&nbsp;)it\./);
  assert.match(campaign, /Found\./);
  assert.match(campaign, /PowerToys/);
  assert.ok(campaign.includes(`href="${installerUrl}"`));
  assert.match(campaign, /name="robots" content="noindex,follow"/);
  assert.match(campaign, /data-meta-pixel-id=""/);
  assert.match(campaign, /href="\.\.\/\.\.\/download\/"/);
  assert.match(campaign, /src="\.\.\/\.\.\/media\/angrymouse-find-demo\.mp4"/);
});

test("ships real Cursor and Laser product proof", async () => {
  const home = await readFile(path.join(site, "index.html"), "utf8");
  assert.match(home, /Find it\. Then point it out\./);
  assert.match(home, /Leave a fading trail\./);
  assert.match(home, /src="media\/angrymouse-laser-settings\.webp"/);
  const campaign = await readFile(path.join(site, "go/shake/index.html"), "utf8");
  assert.match(campaign, /<video[^>]+autoplay[^>]+muted[^>]+playsinline/);
  assert.doesNotMatch(campaign, /<video[^>]+loop/);
  assert.match(home, /<script src="hero-demo\.js" defer><\/script>/);
  assert.match(campaign, /<script src="\.\.\/\.\.\/hero-demo\.js" defer><\/script>/);
  assert.match(await readFile(path.join(site, "hero-demo.js"), "utf8"), /prefers-reduced-motion: reduce/);
  assert.equal(existsSync(path.join(site, "media/angrymouse-find-demo.mp4")), true);
  assert.equal(existsSync(path.join(site, "media/angrymouse-find-demo-poster.webp")), true);
  assert.equal(existsSync(path.join(site, "media/angrymouse-laser-settings.webp")), true);
});

test("publishes privacy and support terms for the free app", async () => {
  const home = await readFile(path.join(site, "index.html"), "utf8");
  for (const route of ["privacy", "support"]) assert.match(home, new RegExp(`href="${route}/"`));

  const privacy = await readFile(path.join(site, "privacy/index.html"), "utf8");
  assert.match(privacy, /github\.com \(GitHub releases\)/);
  assert.match(privacy, /downloads the installer from there/);

  const support = await readFile(path.join(site, "support/index.html"), "utf8");
  assert.ok(support.includes(`href="${repo}/issues"`));

  for (const file of await walk(site)) {
    if (!file.endsWith(".html")) continue;
    assert.doesNotMatch(await readFile(file, "utf8"), /\{[a-z_]+\}/, `Unresolved placeholder in ${file}`);
  }
});

test("references only the optimized logo and WOFF2 font", async () => {
  for (const file of await walk(site)) {
    if (!/\.(?:html|css)$/.test(file)) continue;
    assert.doesNotMatch(await readFile(file, "utf8"), /angrymouse\.png|\.ttf\b/i, `Old logo or TTF font in ${file}`);
  }
  assert.equal(existsSync(path.join(site, "angrymouse-mark.png")), true);
  assert.equal(existsSync(path.join(site, "fonts/BarlowCondensed-ExtraBold.woff2")), true);
});

test("serves every internal URL under the /AngryMouse/ project path", async () => {
  const rootAbsolute = /(?:href|src|poster)="\/|url\(\s*["']?\//;
  for (const file of await walk(site)) {
    if (!/\.(?:html|css|js)$/.test(file) || file === path.join(site, "404.html")) continue;
    assert.doesNotMatch(await readFile(file, "utf8"), rootAbsolute, `Root-absolute URL in ${file}`);
  }
  // GitHub Pages serves 404.html for a missing path at any depth, so only prefixed absolute URLs work there.
  const notFound = await readFile(path.join(site, "404.html"), "utf8");
  const internal = localUrls(notFound);
  assert.ok(internal.length > 0);
  for (const url of internal) assert.match(url, /^\/AngryMouse\//, `404.html must use /AngryMouse/ for ${url}`);
});

test("resolves local page and asset links", async () => {
  for (const file of await walk(site)) {
    if (!/\.(?:html|css)$/.test(file)) continue;
    for (const url of localUrls(await readFile(file, "utf8"))) {
      const clean = url.split(/[?#]/)[0];
      const target = clean.startsWith("/AngryMouse/")
        ? path.join(site, clean.slice("/AngryMouse/".length))
        : path.resolve(path.dirname(file), clean);
      assert.ok(target.startsWith(site), `${url} leaves the site from ${file}`);
      assert.equal(existsSync(target) && (statSync(target).isFile() || existsSync(path.join(target, "index.html"))), true, `${url} from ${file}`);
    }
  }
});

test("uses final slash URLs and no absolute site URLs", async () => {
  assert.equal(existsSync(path.join(site, "sitemap.xml")), false);
  assert.doesNotMatch(await readFile(path.join(site, "robots.txt"), "utf8"), /Sitemap:/);
  const download = await readFile(path.join(site, "download/index.html"), "utf8");
  assert.match(download, /name="robots" content="noindex,follow"/);

  for (const file of await walk(site)) {
    if (!file.endsWith(".html")) continue;
    const html = await readFile(file, "utf8");
    assert.doesNotMatch(html, /href="[^"]*\b(?:download|privacy|support)"/, `Missing final slash in ${file}`);
    assert.doesNotMatch(html, /rel="canonical"|property="og:(?:url|image)"/, `Absolute site URL in ${file}`);
  }
});

test("uses the same shared blocks on home and campaign pages", async () => {
  const home = await readFile(path.join(site, "index.html"), "utf8");
  const campaign = await readFile(path.join(site, "go/shake/index.html"), "utf8");
  const blocks = [/<p class="lede">[\s\S]*?<\/p>/, /<p class="hero-note">[\s\S]*?<\/p>/, /<div class="proof-strip"[\s\S]*?<\/div>/, /<section class="section" id="how">[\s\S]*?<\/section>/, /<section class="section" id="faq">[\s\S]*?<\/section>/, /<section class="section" id="compare">[\s\S]*?<\/section>/, /<section class="section" id="free">[\s\S]*?<\/section>/, /<section class="section">\s*<div class="install-note">[\s\S]*?<\/section>/];
  assert.equal(blocks.length, 8);
  for (const block of blocks) {
    const pick = (html) => html.match(block)?.[0].replace(/>\s+</g, "><");
    assert.ok(pick(home), `Missing ${block} on home`);
    assert.equal(pick(campaign), pick(home), `${block} differs`);
  }
});

function localUrls(text) {
  return [...text.matchAll(/(?:href|src|poster)="([^"]+)"|url\(\s*["']?([^"')]+)/g)]
    .map((match) => match[1] ?? match[2])
    .filter((url) => !/^(?:https?:|mailto:|#)/.test(url));
}

async function walk(directory) {
  const entries = await readdir(directory, { withFileTypes: true });
  const nested = await Promise.all(entries.map((entry) => entry.isDirectory() ? walk(path.join(directory, entry.name)) : path.join(directory, entry.name)));
  return nested.flat();
}

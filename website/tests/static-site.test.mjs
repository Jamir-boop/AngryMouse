import assert from "node:assert/strict";
import { readdir, readFile } from "node:fs/promises";
import { existsSync } from "node:fs";
import path from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

const site = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../public-site");
const routes = ["", "download", "privacy", "support", "thanks"];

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
  assert.match(download, /cannot activate/i);
  const home = await readFile(path.join(site, "index.html"), "utf8");
  assert.match(home, /data-meta-pixel-id=""/);
  assert.doesNotMatch(home, /checkout\.lemonsqueezy\.com|\.exe(?:["?])/i);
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

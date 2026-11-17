// Insert a manual lifetime license (the owner key) into D1.
// Usage: node scripts/add-manual-license.mjs <KEY> [--remote | --persist-to <dir>]
// Default is the local D1. --remote writes to the deployed database (owner only).
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { hashKey, normalizeKey } from '../src/index.js';

const [key, ...extra] = process.argv.slice(2);
if (!key || !/^[A-Z0-9-]{8,256}$/.test(normalizeKey(key))) {
  console.error('Usage: node scripts/add-manual-license.mjs <KEY> [--remote | --persist-to <dir>]');
  console.error('The key must be 8 to 256 characters: letters, digits and hyphens.');
  process.exit(1);
}

const norm = normalizeKey(key);
const now = new Date().toISOString();
// Only hex, a UUID, an ISO date and [A-Z0-9-] go into the SQL, so no quoting is needed.
const sql = `INSERT INTO licenses (id, key_hash, key_last4, plan, status, merchant, merchant_ref, period_end, created_at, updated_at)
VALUES ('${crypto.randomUUID()}', '${await hashKey(norm)}', '${norm.slice(-4)}', 'lifetime', 'active', 'manual', NULL, NULL, '${now}', '${now}');`;

const target = extra.includes('--remote') ? extra : ['--local', ...extra];
const wrangler = fileURLToPath(new URL('../node_modules/wrangler/bin/wrangler.js', import.meta.url));
execFileSync(process.execPath, [wrangler, 'd1', 'execute', 'rattlepop-license', ...target, '--command', sql], {
  cwd: fileURLToPath(new URL('..', import.meta.url)),
  stdio: 'inherit',
});
console.log(`Added manual lifetime license ending in ${norm.slice(-4)}.`);

import { after, before, beforeEach, describe, mock, test } from 'node:test';
import assert from 'node:assert/strict';
import { createHmac } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { getPlatformProxy } from 'wrangler';
import worker, { hashKey, isValid } from '../src/index.js';

const root = fileURLToPath(new URL('..', import.meta.url));
const wranglerBin = join(root, 'node_modules/wrangler/bin/wrangler.js');
const migration = readFileSync(join(root, 'migrations/0001_init.sql'), 'utf8');
const SECRET = 'whsec_test_secret';
const DAY = 24 * 3600 * 1000;

let proxy, env, dir, allow;

before(async () => {
  dir = mkdtempSync(join(tmpdir(), 'rattlepop-license-'));
  proxy = await getPlatformProxy({ persist: { path: join(dir, 'v3') } });
  const stmts = migration.split(';').map((s) => s.trim()).filter(Boolean);
  await proxy.env.DB.batch(stmts.map((s) => proxy.env.DB.prepare(s)));
  env = {
    ...proxy.env,
    CREEM_WEBHOOK_SECRET: SECRET,
    CREEM_PRODUCT_LIFETIME: 'prod_life',
    CREEM_PRODUCT_MONTHLY: 'prod_month',
    CREEM_PRODUCT_YEARLY: 'prod_year',
    RATE_LIMITER: { limit: async () => ({ success: allow }) },
  };
});

after(async () => {
  await proxy?.dispose();
  rmSync(dir, { recursive: true, force: true });
});

beforeEach(async () => {
  mock.restoreAll();
  allow = true;
  await env.DB.batch(['activations', 'licenses', 'webhook_events'].map((t) => env.DB.prepare(`DELETE FROM ${t}`)));
});

const post = (path, body, headers = {}, e = env) =>
  worker.fetch(
    new Request(`https://license.rattlepop.click${path}`, {
      method: 'POST',
      headers: { 'content-type': 'application/json', 'cf-connecting-ip': '203.0.113.7', ...headers },
      body: typeof body === 'string' ? body : JSON.stringify(body),
    }),
    e,
  );

const api = async (path, body, e) => {
  const res = await post(path, body, {}, e);
  return { status: res.status, body: await res.json() };
};

const sign = (raw, secret = SECRET) => createHmac('sha256', secret).update(raw).digest('hex');

async function hook(payload, sig) {
  const raw = JSON.stringify(payload);
  const res = await post('/webhooks/creem', raw, sig === null ? {} : { 'creem-signature': sig ?? sign(raw) });
  return { status: res.status, body: await res.json() };
}

let n = 0;
const evtId = () => `evt_${++n}`;
const iso = (ms) => new Date(ms).toISOString();

// Shapes follow https://docs.creem.io/code/webhooks
const checkout = ({ key, product = 'prod_life', sub, order = 'ord_1', periodEnd, id = evtId() }) => ({
  id,
  eventType: 'checkout.completed',
  created_at: Date.now(),
  object: {
    id: 'ch_1',
    object: 'checkout',
    order: { id: order, product, type: sub ? 'recurring' : 'onetime' },
    product: { id: product, billing_type: sub ? 'recurring' : 'onetime' },
    customer: { id: 'cust_1', email: 'buyer@example.com', name: 'Buyer' },
    ...(sub && { subscription: { id: sub, status: 'active', current_period_end_date: periodEnd } }),
    license_keys: [{ id: 'lk_1', object: 'license', product_id: product, key, status: 'active' }],
  },
});
const subEvent = (eventType, sub, periodEnd, id = evtId()) => ({
  id,
  eventType,
  object: { id: sub, object: 'subscription', status: 'active', current_period_end_date: periodEnd, customer: { email: 'buyer@example.com' } },
});
const refundEvent = (eventType, { sub, order }, id = evtId()) => ({
  id,
  eventType,
  object: { id: 'ref_1', order: { id: order, type: sub ? 'recurring' : 'onetime' }, ...(sub && { subscription: { id: sub } }) },
});

const license = async (key) => env.DB.prepare('SELECT * FROM licenses WHERE key_hash = ?').bind(await hashKey(key)).first();

async function addLicense(key, { plan = 'lifetime', status = 'active', periodEnd = null, ref = 'ord_x' } = {}) {
  const now = iso(Date.now());
  await env.DB.prepare(
    `INSERT INTO licenses (id, key_hash, key_last4, plan, status, merchant, merchant_ref, period_end, created_at, updated_at)
     VALUES (?, ?, ?, ?, ?, 'creem', ?, ?, ?, ?)`,
  )
    .bind(crypto.randomUUID(), await hashKey(key), key.slice(-4), plan, status, ref, periodEnd, now, now)
    .run();
}

describe('webhook signature', () => {
  const payload = () => checkout({ key: 'SIG-KEY-0001' });

  test('valid signature is accepted', async () => {
    assert.equal((await hook(payload())).status, 200);
    assert.ok(await license('SIG-KEY-0001'));
  });

  test('bad signature is rejected with no change', async () => {
    const p = payload();
    assert.equal((await hook(p, sign(JSON.stringify(p), 'wrong'))).status, 401);
    assert.equal((await hook(p, 'not-hex')).status, 401);
    assert.equal(await license('SIG-KEY-0001'), null);
  });

  test('missing signature is rejected', async () => {
    assert.equal((await hook(payload(), null)).status, 401);
  });

  test('a missing secret is an internal failure (5xx)', async () => {
    mock.method(console, 'error', () => {});
    const raw = JSON.stringify(payload());
    const res = await post('/webhooks/creem', raw, { 'creem-signature': sign(raw) }, { ...env, CREEM_WEBHOOK_SECRET: undefined });
    assert.equal(res.status, 500);
    assert.deepEqual(await res.json(), { error: 'server_error' });
  });
});

describe('webhook events', () => {
  test('checkout.completed creates a lifetime license from the order', async () => {
    assert.equal((await hook(checkout({ key: '  life-key-abcd ', order: 'ord_9' }))).status, 200);
    const l = await license('LIFE-KEY-ABCD');
    assert.equal(l.plan, 'lifetime');
    assert.equal(l.status, 'active');
    assert.equal(l.merchant, 'creem');
    assert.equal(l.merchant_ref, 'ord_9');
    assert.equal(l.period_end, null);
    assert.equal(l.max_devices, 3);
    assert.equal(l.key_last4, 'ABCD');
  });

  test('checkout.completed for a subscription stores the subscription ID and period end', async () => {
    const end = iso(Date.now() + 30 * DAY);
    await hook(checkout({ key: 'MONTH-KEY-1', product: 'prod_month', sub: 'sub_1', periodEnd: end }));
    const l = await license('MONTH-KEY-1');
    assert.equal(l.plan, 'monthly');
    assert.equal(l.merchant_ref, 'sub_1');
    assert.equal(l.period_end, end);
    await hook(checkout({ key: 'YEAR-KEY-1', product: 'prod_year', sub: 'sub_2', periodEnd: end }));
    assert.equal((await license('YEAR-KEY-1')).plan, 'yearly');
  });

  test('checkout.completed with an unknown product is a 5xx and is retried later', async () => {
    mock.method(console, 'error', () => {});
    const p = checkout({ key: 'BAD-PROD-1', product: 'prod_other' });
    assert.equal((await hook(p)).status, 500);
    assert.equal(await license('BAD-PROD-1'), null);
    // Not recorded as seen: the retry is processed once the vars are fixed.
    const raw = JSON.stringify(p);
    const res = await post('/webhooks/creem', raw, { 'creem-signature': sign(raw) }, { ...env, CREEM_PRODUCT_LIFETIME: 'prod_other' });
    assert.equal(res.status, 200);
    assert.ok(await license('BAD-PROD-1'));
  });

  test('subscription.active and subscription.paid set active and period_end', async () => {
    await addLicense('SUB-KEY-1', { plan: 'monthly', status: 'inactive', periodEnd: iso(Date.now() - 10 * DAY), ref: 'sub_a' });
    const end1 = iso(Date.now() + 30 * DAY);
    await hook(subEvent('subscription.active', 'sub_a', end1));
    let l = await license('SUB-KEY-1');
    assert.equal(l.status, 'active');
    assert.equal(l.period_end, end1);
    const end2 = iso(Date.now() + 60 * DAY);
    await hook(subEvent('subscription.paid', 'sub_a', end2));
    l = await license('SUB-KEY-1');
    assert.equal(l.period_end, end2);
  });

  for (const type of ['subscription.canceled', 'subscription.expired', 'subscription.unpaid']) {
    test(`${type} changes nothing`, async () => {
      const end = iso(Date.now() + 5 * DAY);
      await addLicense('SUB-KEY-2', { plan: 'monthly', periodEnd: end, ref: 'sub_b' });
      assert.equal((await hook(subEvent(type, 'sub_b', iso(Date.now())))).status, 200);
      const l = await license('SUB-KEY-2');
      assert.equal(l.status, 'active');
      assert.equal(l.period_end, end);
    });
  }

  test('checkout.completed for a subscription with no valid period end is a 5xx and stores nothing', async () => {
    mock.method(console, 'error', () => {});
    for (const periodEnd of [undefined, 'not a date']) {
      const p = checkout({ key: 'NO-END-1', product: 'prod_month', sub: 'sub_n', periodEnd });
      assert.equal((await hook(p)).status, 500);
    }
    assert.equal(await license('NO-END-1'), null);
    assert.equal((await env.DB.prepare('SELECT COUNT(*) AS c FROM webhook_events').first()).c, 0);
  });

  test('subscription.active or subscription.paid with no valid period end is a 5xx and changes nothing', async () => {
    mock.method(console, 'error', () => {});
    const end = iso(Date.now() + 5 * DAY);
    await addLicense('NO-END-2', { plan: 'monthly', periodEnd: end, ref: 'sub_m' });
    assert.equal((await hook(subEvent('subscription.active', 'sub_m', undefined))).status, 500);
    assert.equal((await hook(subEvent('subscription.paid', 'sub_m', 'garbage'))).status, 500);
    assert.equal((await license('NO-END-2')).period_end, end);
  });

  for (const type of ['refund.created', 'dispute.created']) {
    test(`${type} sets inactive (subscription and one-time order)`, async () => {
      await addLicense('REF-SUB-1', { plan: 'monthly', periodEnd: iso(Date.now() + DAY), ref: 'sub_d' });
      await addLicense('REF-LIFE-1', { ref: 'ord_d' });
      await addLicense('OTHER-KEY-1', { ref: 'ord_other' });
      await hook(refundEvent(type, { sub: 'sub_d', order: 'ord_sub_d' }));
      await hook(refundEvent(type, { order: 'ord_d' }));
      assert.equal((await license('REF-SUB-1')).status, 'inactive');
      assert.equal((await license('REF-LIFE-1')).status, 'inactive');
      assert.equal((await license('OTHER-KEY-1')).status, 'active');
    });
  }

  test('unknown events answer 200 with no change', async () => {
    await addLicense('UNK-KEY-1', { ref: 'sub_e' });
    const res = await hook({ id: evtId(), eventType: 'subscription.trialing', object: { id: 'sub_e' } });
    assert.equal(res.status, 200);
    assert.equal((await license('UNK-KEY-1')).status, 'active');
  });

  test('a malformed signed payload is a 400', async () => {
    assert.equal((await hook({ hello: 'world' })).status, 400);
    const raw = 'not json';
    assert.equal((await post('/webhooks/creem', raw, { 'creem-signature': sign(raw) })).status, 400);
  });

  test('the same event ID is applied only once', async () => {
    await addLicense('IDEM-KEY-1', { ref: 'ord_i' });
    const refund = refundEvent('refund.created', { order: 'ord_i' });
    assert.equal((await hook(refund)).status, 200);
    // The owner reactivates by hand; a retried refund must not undo it.
    await env.DB.prepare("UPDATE licenses SET status = 'active'").run();
    const again = await hook(refund);
    assert.equal(again.status, 200);
    assert.equal(again.body.duplicate, true);
    assert.equal((await license('IDEM-KEY-1')).status, 'active');
    const { c } = await env.DB.prepare('SELECT COUNT(*) AS c FROM webhook_events').first();
    assert.equal(c, 1);
  });

  test('only the key hash and last 4 characters are stored, and no email', async () => {
    const key = 'PLAIN-SECRET-KEY-9876';
    await hook(checkout({ key: key.toLowerCase(), sub: 'sub_p', product: 'prod_month', periodEnd: iso(Date.now() + DAY) }));
    const l = await license(key);
    assert.equal(l.key_hash, await hashKey(key));
    assert.match(l.key_hash, /^[0-9a-f]{64}$/);
    assert.equal(l.key_last4, '9876');
    const dump = [];
    for (const t of ['licenses', 'activations', 'webhook_events']) dump.push(JSON.stringify((await env.DB.prepare(`SELECT * FROM ${t}`).all()).results));
    const all = dump.join('\n').toUpperCase();
    assert.ok(!all.includes(key), 'plain key stored');
    assert.ok(!all.includes('BUYER@EXAMPLE.COM'), 'email stored');
    const cols = (await env.DB.prepare('SELECT name FROM pragma_table_info(?)').bind('licenses').all()).results.map((r) => r.name);
    assert.ok(!cols.some((c) => /email|^key$/.test(c)));
  });
});

describe('app API', () => {
  test('activate, validate, deactivate', async () => {
    await addLicense('APP-KEY-1');
    const a = await api('/v1/activate', { license_key: ' app-key-1 ', install_id: 'pc-1' });
    assert.equal(a.status, 200);
    assert.equal(a.body.plan, 'lifetime');
    assert.equal(a.body.status, 'active');
    assert.match(a.body.instance_id, /^[0-9a-f-]{36}$/);

    const again = await api('/v1/activate', { license_key: 'APP-KEY-1', install_id: 'pc-1' });
    assert.deepEqual(again.body, a.body, 'same install gets the same activation');

    await env.DB.prepare('UPDATE activations SET last_seen_at = ?').bind(iso(Date.now() - DAY)).run();
    const v = await api('/v1/validate', { license_key: 'APP-KEY-1', instance_id: a.body.instance_id });
    assert.equal(v.status, 200);
    assert.deepEqual(v.body, { instance_id: a.body.instance_id, plan: 'lifetime', status: 'active' });
    const { last_seen_at } = await env.DB.prepare('SELECT last_seen_at FROM activations').first();
    assert.ok(Date.parse(last_seen_at) > Date.now() - 60_000, 'validate updates last_seen_at');

    const d = await api('/v1/deactivate', { license_key: 'APP-KEY-1', instance_id: a.body.instance_id });
    assert.deepEqual(d, { status: 200, body: { deactivated: true } });
    const d2 = await api('/v1/deactivate', { license_key: 'APP-KEY-1', instance_id: a.body.instance_id });
    assert.deepEqual(d2, { status: 200, body: { deactivated: true } }, 'unknown instance is idempotent');

    assert.deepEqual(await api('/v1/validate', { license_key: 'APP-KEY-1', instance_id: a.body.instance_id }), {
      status: 404,
      body: { error: 'not_found' },
    });
  });

  test('unknown key or instance is not_found', async () => {
    await addLicense('APP-KEY-2');
    assert.deepEqual(await api('/v1/activate', { license_key: 'NOPE', install_id: 'pc' }), { status: 404, body: { error: 'not_found' } });
    assert.equal((await api('/v1/validate', { license_key: 'NOPE', instance_id: 'x' })).status, 404);
    assert.equal((await api('/v1/deactivate', { license_key: 'NOPE', instance_id: 'x' })).status, 404);
    assert.equal((await api('/v1/validate', { license_key: 'APP-KEY-2', instance_id: crypto.randomUUID() })).status, 404);
  });

  test('an instance of another license is not_found', async () => {
    await addLicense('APP-KEY-3');
    await addLicense('APP-KEY-4');
    const a = await api('/v1/activate', { license_key: 'APP-KEY-3', install_id: 'pc' });
    assert.equal((await api('/v1/validate', { license_key: 'APP-KEY-4', instance_id: a.body.instance_id })).status, 404);
  });

  test('device limit is 409 and a deactivation frees a seat', async () => {
    await addLicense('LIMIT-KEY-1');
    const ids = [];
    for (const pc of ['pc-1', 'pc-2', 'pc-3']) ids.push((await api('/v1/activate', { license_key: 'LIMIT-KEY-1', install_id: pc })).body.instance_id);
    assert.deepEqual(await api('/v1/activate', { license_key: 'LIMIT-KEY-1', install_id: 'pc-4' }), {
      status: 409,
      body: { error: 'device_limit' },
    });
    assert.equal((await api('/v1/activate', { license_key: 'LIMIT-KEY-1', install_id: 'pc-2' })).status, 200, 'existing install still works');
    await api('/v1/deactivate', { license_key: 'LIMIT-KEY-1', instance_id: ids[0] });
    assert.equal((await api('/v1/activate', { license_key: 'LIMIT-KEY-1', install_id: 'pc-4' })).status, 200);
  });

  test('an activation not seen for 60 days does not count against the limit', async () => {
    await addLicense('STALE-KEY-1');
    const first = await api('/v1/activate', { license_key: 'STALE-KEY-1', install_id: 'dead-pc' });
    for (const pc of ['pc-2', 'pc-3']) await api('/v1/activate', { license_key: 'STALE-KEY-1', install_id: pc });
    await env.DB.prepare('UPDATE activations SET last_seen_at = ? WHERE id = ?').bind(iso(Date.now() - 61 * DAY), first.body.instance_id).run();
    assert.equal((await api('/v1/activate', { license_key: 'STALE-KEY-1', install_id: 'pc-4' })).status, 200);
    // The dead PC came back, but now all 3 seats are live.
    assert.equal((await api('/v1/activate', { license_key: 'STALE-KEY-1', install_id: 'dead-pc' })).status, 409);
  });

  test('inactive license is 403 on activate and validate', async () => {
    await addLicense('INACT-KEY-1');
    const a = await api('/v1/activate', { license_key: 'INACT-KEY-1', install_id: 'pc' });
    await env.DB.prepare("UPDATE licenses SET status = 'inactive'").run();
    assert.deepEqual(await api('/v1/activate', { license_key: 'INACT-KEY-1', install_id: 'pc' }), { status: 403, body: { error: 'inactive' } });
    assert.deepEqual(await api('/v1/validate', { license_key: 'INACT-KEY-1', instance_id: a.body.instance_id }), {
      status: 403,
      body: { error: 'inactive' },
    });
    assert.equal((await api('/v1/deactivate', { license_key: 'INACT-KEY-1', instance_id: a.body.instance_id })).status, 200);
  });

  test('period end plus 3 days grace', async () => {
    const now = Date.now();
    assert.equal(isValid({ status: 'active', period_end: null }, now), true);
    assert.equal(isValid({ status: 'inactive', period_end: null }, now), false);
    assert.equal(isValid({ status: 'active', period_end: iso(now - 3 * DAY + 60_000) }, now), true);
    assert.equal(isValid({ status: 'active', period_end: iso(now - 3 * DAY) }, now), false);

    await addLicense('GRACE-IN-1', { plan: 'monthly', periodEnd: iso(now - 2 * DAY) });
    await addLicense('GRACE-OUT-1', { plan: 'monthly', periodEnd: iso(now - 4 * DAY) });
    const ok = await api('/v1/activate', { license_key: 'GRACE-IN-1', install_id: 'pc' });
    assert.equal(ok.status, 200);
    assert.equal(ok.body.plan, 'monthly');
    assert.equal((await api('/v1/activate', { license_key: 'GRACE-OUT-1', install_id: 'pc' })).status, 403);
  });

  test('bad input is 400', async () => {
    const bad = [
      'not json',
      '[]',
      'null',
      '"text"',
      {},
      { license_key: 'K' },
      { install_id: 'pc' },
      { license_key: '', install_id: 'pc' },
      { license_key: '   ', install_id: 'pc' },
      { license_key: 123, install_id: 'pc' },
      { license_key: 'K', install_id: { a: 1 } },
      { license_key: 'K'.repeat(300), install_id: 'pc' },
      { license_key: 'K', install_id: 'x'.repeat(5000) },
    ];
    for (const body of bad) assert.deepEqual(await api('/v1/activate', body), { status: 400, body: { error: 'bad_request' } }, JSON.stringify(body).slice(0, 40));
    assert.equal((await api('/v1/validate', { license_key: 'K' })).status, 400);
    assert.equal((await api('/v1/deactivate', { instance_id: 'x' })).status, 400);
  });

  test('unknown path or method is a JSON 404', async () => {
    assert.deepEqual(await api('/v1/other', {}), { status: 404, body: { error: 'not_found' } });
    const res = await worker.fetch(new Request('https://license.rattlepop.click/v1/activate'), env);
    assert.equal(res.status, 404);
    assert.deepEqual(await res.json(), { error: 'not_found' });
  });

  test('rate limit is 429 and is keyed by client IP', async () => {
    let seen;
    allow = false;
    const e = { ...env, RATE_LIMITER: { limit: async (o) => ((seen = o), { success: allow }) } };
    assert.deepEqual(await api('/v1/activate', { license_key: 'K', install_id: 'pc' }, e), { status: 429, body: { error: 'rate_limited' } });
    assert.deepEqual(seen, { key: '203.0.113.7' });
  });

  test('an internal failure is a 500 JSON answer', async () => {
    const broken = { ...env, DB: { prepare: () => { throw new Error('D1 down'); } } };
    mock.method(console, 'error', () => {});
    assert.deepEqual(await api('/v1/activate', { license_key: 'K', install_id: 'pc' }, broken), { status: 500, body: { error: 'server_error' } });
  });
});

describe('owner key script', () => {
  test('adds a manual lifetime license with only the hash stored', async () => {
    const d = mkdtempSync(join(tmpdir(), 'rattlepop-owner-'));
    const run = (args) => execFileSync(process.execPath, args, { cwd: root, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] });
    try {
      run([wranglerBin, 'd1', 'migrations', 'apply', 'rattlepop-license', '--local', '--persist-to', d]);
      run(['scripts/add-manual-license.mjs', 'owner-key-abcd-1234', '--persist-to', d]);
      const out = run([wranglerBin, 'd1', 'execute', 'rattlepop-license', '--local', '--persist-to', d, '--json', '--command', 'SELECT * FROM licenses']);
      const [row] = JSON.parse(out)[0].results;
      assert.equal(row.plan, 'lifetime');
      assert.equal(row.merchant, 'manual');
      assert.equal(row.status, 'active');
      assert.equal(row.period_end, null);
      assert.equal(row.key_last4, '1234');
      assert.equal(row.key_hash, await hashKey('OWNER-KEY-ABCD-1234'));
      assert.ok(!out.toUpperCase().includes('OWNER-KEY-ABCD-1234'));
      assert.throws(() => run(['scripts/add-manual-license.mjs', "bad'key"]));
    } finally {
      rmSync(d, { recursive: true, force: true });
    }
  });
});

import { parseCreem, verifyCreem } from './creem.js';

const MAX_BODY = 4096;
const SEAT_WINDOW_MS = 60 * 24 * 3600 * 1000;
const GRACE_MS = 3 * 24 * 3600 * 1000;
const MAX_FIELD = 256;

const json = (body, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'content-type': 'application/json' } });
const fail = (code, status) => json({ error: code }, status);

export const normalizeKey = (key) => key.trim().toUpperCase();

export async function hashKey(key) {
  const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(normalizeKey(key)));
  return [...new Uint8Array(digest)].map((b) => b.toString(16).padStart(2, '0')).join('');
}

export function isValid(license, now = Date.now()) {
  return license.status === 'active' && (license.period_end === null || Date.parse(license.period_end) + GRACE_MS > now);
}

export default {
  async fetch(request, env) {
    try {
      const { pathname } = new URL(request.url);
      if (request.method !== 'POST') return fail('not_found', 404);
      if (pathname === '/webhooks/creem') return await creemWebhook(request, env);
      const handler = { '/v1/activate': activate, '/v1/validate': validate, '/v1/deactivate': deactivate }[pathname];
      if (!handler) return fail('not_found', 404);

      const ip = request.headers.get('cf-connecting-ip') ?? 'unknown';
      if (!(await env.RATE_LIMITER.limit({ key: ip })).success) return fail('rate_limited', 429);

      const body = await readBody(request);
      if (!body) return fail('bad_request', 400);
      return await handler(body, env);
    } catch (err) {
      console.error(err);
      return fail('server_error', 500);
    }
  },
};

async function readBody(request) {
  if (Number(request.headers.get('content-length') ?? 0) > MAX_BODY) return null;
  const text = await request.text();
  if (new TextEncoder().encode(text).length > MAX_BODY) return null;
  let body;
  try {
    body = JSON.parse(text);
  } catch {
    return null;
  }
  return body && typeof body === 'object' && !Array.isArray(body) ? body : null;
}

const str = (v) => typeof v === 'string' && v.trim() !== '' && v.length <= MAX_FIELD;

async function findLicense(env, key) {
  return env.DB.prepare('SELECT * FROM licenses WHERE key_hash = ?').bind(await hashKey(key)).first();
}

async function activate(body, env) {
  if (!str(body.license_key) || !str(body.install_id)) return fail('bad_request', 400);
  const license = await findLicense(env, body.license_key);
  if (!license) return fail('not_found', 404);
  if (!isValid(license)) return fail('inactive', 403);

  const now = new Date();
  const nowIso = now.toISOString();
  const cutoff = new Date(now - SEAT_WINDOW_MS).toISOString();
  const existing = await env.DB.prepare('SELECT * FROM activations WHERE license_id = ? AND install_id = ?')
    .bind(license.id, body.install_id)
    .first();
  if (!existing || existing.last_seen_at < cutoff) {
    // shortcut: count-then-insert is not atomic; two parallel activations can pass max_devices by one.
    const { live } = await env.DB.prepare(
      'SELECT COUNT(*) AS live FROM activations WHERE license_id = ? AND last_seen_at >= ? AND install_id != ?',
    )
      .bind(license.id, cutoff, body.install_id)
      .first();
    if (live >= license.max_devices) return fail('device_limit', 409);
  }

  let instanceId = existing?.id;
  if (existing) {
    await env.DB.prepare('UPDATE activations SET last_seen_at = ? WHERE id = ?').bind(nowIso, existing.id).run();
  } else {
    instanceId = crypto.randomUUID();
    await env.DB.prepare(
      'INSERT INTO activations (id, license_id, install_id, created_at, last_seen_at) VALUES (?, ?, ?, ?, ?)',
    )
      .bind(instanceId, license.id, body.install_id, nowIso, nowIso)
      .run();
  }
  return json({ instance_id: instanceId, plan: license.plan, status: 'active' });
}

async function validate(body, env) {
  if (!str(body.license_key) || !str(body.instance_id)) return fail('bad_request', 400);
  const license = await findLicense(env, body.license_key);
  if (!license) return fail('not_found', 404);
  const { meta } = await env.DB.prepare('UPDATE activations SET last_seen_at = ? WHERE id = ? AND license_id = ?')
    .bind(new Date().toISOString(), body.instance_id, license.id)
    .run();
  if (!meta.changes) return fail('not_found', 404);
  if (!isValid(license)) return fail('inactive', 403);
  return json({ instance_id: body.instance_id, plan: license.plan, status: 'active' });
}

async function deactivate(body, env) {
  if (!str(body.license_key) || !str(body.instance_id)) return fail('bad_request', 400);
  const license = await findLicense(env, body.license_key);
  if (!license) return fail('not_found', 404);
  await env.DB.prepare('DELETE FROM activations WHERE id = ? AND license_id = ?').bind(body.instance_id, license.id).run();
  return json({ deactivated: true });
}

async function creemWebhook(request, env) {
  const raw = await request.text();
  if (!(await verifyCreem(raw, request.headers.get('creem-signature'), env.CREEM_WEBHOOK_SECRET))) {
    return fail('bad_signature', 401);
  }
  let payload;
  try {
    payload = JSON.parse(raw);
  } catch {
    return fail('bad_request', 400);
  }
  const ev = parseCreem(payload, env);
  if (!ev) return fail('bad_request', 400);
  return applyEvent(env, 'creem', ev);
}

// MoR-neutral: applies one adapter result, once per event ID.
async function applyEvent(env, merchant, ev) {
  const seen = await env.DB.prepare('SELECT 1 FROM webhook_events WHERE merchant = ? AND event_id = ?')
    .bind(merchant, ev.event_id)
    .first();
  if (seen) return json({ ok: true, duplicate: true });

  const now = new Date().toISOString();
  const stmts = [
    env.DB.prepare('INSERT INTO webhook_events (merchant, event_id, received_at) VALUES (?, ?, ?)').bind(merchant, ev.event_id, now),
  ];
  if (ev.action === 'upsert') {
    for (const key of ev.keys) {
      const norm = normalizeKey(key);
      stmts.push(
        env.DB.prepare(
          `INSERT INTO licenses (id, key_hash, key_last4, plan, status, merchant, merchant_ref, period_end, created_at, updated_at)
           VALUES (?, ?, ?, ?, 'active', ?, ?, ?, ?, ?)
           ON CONFLICT (key_hash) DO UPDATE SET plan = excluded.plan, status = 'active', merchant = excluded.merchant,
             merchant_ref = excluded.merchant_ref, period_end = excluded.period_end, updated_at = excluded.updated_at`,
        ).bind(crypto.randomUUID(), await hashKey(norm), norm.slice(-4), ev.plan, merchant, ev.ref ?? null, ev.period_end, now, now),
      );
    }
  } else if (ev.action === 'activate' && ev.ref) {
    stmts.push(
      env.DB.prepare("UPDATE licenses SET status = 'active', period_end = ?, updated_at = ? WHERE merchant = ? AND merchant_ref = ?")
        .bind(ev.period_end, now, merchant, ev.ref),
    );
  } else if (ev.action === 'deactivate' && ev.ref) {
    stmts.push(
      env.DB.prepare("UPDATE licenses SET status = 'inactive', updated_at = ? WHERE merchant = ? AND merchant_ref = ?")
        .bind(now, merchant, ev.ref),
    );
  }
  try {
    await env.DB.batch(stmts);
  } catch (err) {
    // A parallel delivery of the same event won the insert.
    if (/UNIQUE/i.test(String(err?.message)) && (await isDuplicate(env, merchant, ev.event_id))) {
      return json({ ok: true, duplicate: true });
    }
    throw err;
  }
  return json({ ok: true });
}

async function isDuplicate(env, merchant, eventId) {
  return !!(await env.DB.prepare('SELECT 1 FROM webhook_events WHERE merchant = ? AND event_id = ?').bind(merchant, eventId).first());
}

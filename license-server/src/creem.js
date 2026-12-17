// Creem adapter: verify the signature, then turn the payload into
// { event_id, action, keys?, plan?, ref, period_end? }.
// Field paths: https://docs.creem.io/code/webhooks

export async function verifyCreem(rawBody, signatureHex, secret) {
  if (!secret) throw new Error('CREEM_WEBHOOK_SECRET is not set');
  if (!signatureHex || !/^[0-9a-f]{64}$/i.test(signatureHex)) return false;
  const sig = new Uint8Array(signatureHex.match(/../g).map((h) => parseInt(h, 16)));
  const enc = new TextEncoder();
  const key = await crypto.subtle.importKey('raw', enc.encode(secret), { name: 'HMAC', hash: 'SHA-256' }, false, ['verify']);
  return crypto.subtle.verify('HMAC', key, sig, enc.encode(rawBody));
}

// A subscription with no period end would never expire, so a missing or bad date is a 5xx (Creem retries).
function periodEnd(v, eventId) {
  const ms = typeof v === 'string' ? Date.parse(v) : NaN;
  if (Number.isNaN(ms)) throw new Error(`event ${eventId} has no valid current_period_end_date`);
  return new Date(ms).toISOString();
}

export function parseCreem(payload, env) {
  const event_id = payload?.id;
  const type = payload?.eventType;
  const o = payload?.object;
  if (typeof event_id !== 'string' || !event_id || typeof type !== 'string' || !o) return null;

  switch (type) {
    case 'checkout.completed': {
      const productId = o.product?.id ?? o.order?.product;
      const plan = productPlan(productId, env);
      // An unknown product or a sale with no key is our config error: 5xx, so Creem retries it.
      if (!plan) throw new Error(`unknown Creem product: ${productId}`);
      const keys = (o.license_keys ?? []).map((k) => k?.key).filter((k) => typeof k === 'string' && k.trim());
      if (!keys.length) throw new Error(`checkout ${o.id} has no license key`);
      return {
        event_id,
        action: 'upsert',
        keys,
        plan,
        ref: o.subscription?.id ?? o.order?.id,
        period_end: plan === 'lifetime' ? null : periodEnd(o.subscription?.current_period_end_date, event_id),
      };
    }
    case 'subscription.active':
    case 'subscription.paid':
      return { event_id, action: 'activate', ref: o.id, period_end: periodEnd(o.current_period_end_date, event_id) };
    case 'refund.created':
    case 'dispute.created':
      return { event_id, action: 'deactivate', ref: o.subscription?.id ?? o.order?.id };
    // subscription.canceled, .expired and .unpaid are not terminal at Creem (retries continue):
    // period_end plus grace ends the license.
    default:
      return { event_id, action: 'none' };
  }
}

function productPlan(productId, env) {
  if (!productId) return null;
  if (productId === env.CREEM_PRODUCT_LIFETIME) return 'lifetime';
  if (productId === env.CREEM_PRODUCT_MONTHLY) return 'monthly';
  if (productId === env.CREEM_PRODUCT_YEARLY) return 'yearly';
  return null;
}

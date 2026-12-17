CREATE TABLE licenses (
  id TEXT PRIMARY KEY,
  key_hash TEXT NOT NULL UNIQUE,
  key_last4 TEXT NOT NULL,
  plan TEXT NOT NULL CHECK (plan IN ('lifetime', 'monthly', 'yearly')),
  status TEXT NOT NULL CHECK (status IN ('active', 'inactive')),
  max_devices INTEGER NOT NULL DEFAULT 3,
  merchant TEXT NOT NULL CHECK (merchant IN ('creem', 'dodo', 'manual')),
  merchant_ref TEXT,
  period_end TEXT,
  created_at TEXT NOT NULL,
  updated_at TEXT NOT NULL
);

CREATE INDEX licenses_merchant_ref ON licenses (merchant, merchant_ref);

CREATE TABLE activations (
  id TEXT PRIMARY KEY,
  license_id TEXT NOT NULL REFERENCES licenses (id),
  install_id TEXT NOT NULL,
  created_at TEXT NOT NULL,
  last_seen_at TEXT NOT NULL,
  UNIQUE (license_id, install_id)
);

CREATE TABLE webhook_events (
  merchant TEXT NOT NULL,
  event_id TEXT NOT NULL,
  received_at TEXT NOT NULL,
  PRIMARY KEY (merchant, event_id)
);

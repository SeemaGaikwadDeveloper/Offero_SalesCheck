-- Offero schema v5: consumer accounts, favourites, alert preferences, consents (double opt-in),
-- notification outbox (Phase 4).

-- ---------------------------------------------------------------- favourites
CREATE TABLE favourite_retailers (
    user_id     uuid NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    retailer_id uuid NOT NULL REFERENCES retailers (id) ON DELETE CASCADE,
    created_at  timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (user_id, retailer_id)
);
CREATE INDEX ix_favourite_retailers_retailer ON favourite_retailers (retailer_id);

CREATE TABLE favourite_brands (
    user_id    uuid NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    brand_id   uuid NOT NULL REFERENCES brands (id) ON DELETE CASCADE,
    created_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (user_id, brand_id)
);
CREATE INDEX ix_favourite_brands_brand ON favourite_brands (brand_id);

CREATE TABLE favourite_stores (
    user_id    uuid NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    store_id   uuid NOT NULL REFERENCES stores (id) ON DELETE CASCADE,
    created_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (user_id, store_id)
);
CREATE INDEX ix_favourite_stores_store ON favourite_stores (store_id);

-- ---------------------------------------------------------------- alert preferences
CREATE TABLE alert_preferences (
    user_id             uuid PRIMARY KEY REFERENCES users (id) ON DELETE CASCADE,
    email_enabled       boolean NOT NULL DEFAULT true,
    notify_new_sales    boolean NOT NULL DEFAULT true,
    notify_ending_soon  boolean NOT NULL DEFAULT true,
    ending_soon_hours   integer NOT NULL DEFAULT 24 CHECK (ending_soon_hours BETWEEN 1 AND 72),
    frequency           integer NOT NULL DEFAULT 1 CHECK (frequency IN (1, 2)),           -- instant, daily digest
    digest_hour         integer NOT NULL DEFAULT 8 CHECK (digest_hour BETWEEN 0 AND 23),  -- Europe/Berlin
    min_discount_pct    integer NULL CHECK (min_discount_pct BETWEEN 1 AND 90),
    home_postcode       text NULL CHECK (home_postcode ~ '^[0-9]{5}$'),
    home_location       geography(Point, 4326) NULL,
    radius_km           integer NOT NULL DEFAULT 10 CHECK (radius_km BETWEEN 1 AND 50),
    include_online      boolean NOT NULL DEFAULT true,
    category_ids        uuid[] NOT NULL DEFAULT '{}',
    sale_types          integer[] NOT NULL DEFAULT '{}',
    max_emails_per_day  integer NOT NULL DEFAULT 3 CHECK (max_emails_per_day BETWEEN 1 AND 10),
    created_at          timestamptz NOT NULL DEFAULT now(),
    updated_at          timestamptz NOT NULL DEFAULT now()
);

-- ---------------------------------------------------------------- consents (append-only proof)
CREATE TABLE consents (
    id             uuid PRIMARY KEY,
    user_id        uuid NULL REFERENCES users (id) ON DELETE SET NULL,   -- de-linked when the account is deleted
    subject_id     uuid NOT NULL,                                         -- the (former) user id, kept as pseudonymous proof
    purpose        integer NOT NULL CHECK (purpose IN (1)),               -- 1 email alerts
    granted        boolean NOT NULL,
    policy_version text NOT NULL,
    source         integer NOT NULL CHECK (source IN (1, 2, 3, 4)),       -- settings, double opt-in, unsubscribe link, account deletion
    ip_hash        text NULL,
    user_agent     text NULL,
    created_at     timestamptz NOT NULL
);
CREATE INDEX ix_consents_user_purpose ON consents (user_id, purpose, created_at DESC);

CREATE TABLE email_optin_tokens (
    id           uuid PRIMARY KEY,
    user_id      uuid NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    purpose      integer NOT NULL CHECK (purpose IN (1)),
    token_hash   text NOT NULL UNIQUE,
    expires_at   timestamptz NOT NULL,
    confirmed_at timestamptz NULL,
    created_at   timestamptz NOT NULL
);
CREATE INDEX ix_email_optin_tokens_user ON email_optin_tokens (user_id);

-- ---------------------------------------------------------------- outbox
-- One row per e-mail to send (account mails) or per sale to tell a user about (alert items).
-- Alert items due for the same user are sent together in one e-mail (instant or daily digest).
CREATE TABLE notification_outbox (
    id            uuid PRIMARY KEY,
    user_id       uuid NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    channel       integer NOT NULL DEFAULT 1 CHECK (channel IN (1)),                   -- e-mail
    kind          integer NOT NULL CHECK (kind IN (1, 2, 3, 4, 5)),                    -- new sale, ending soon, confirm e-mail, reset password, alerts opt-in
    sale_id       uuid NULL REFERENCES sales (id) ON DELETE CASCADE,
    dedupe_key    text NOT NULL UNIQUE,
    payload       jsonb NOT NULL DEFAULT '{}'::jsonb,
    status        integer NOT NULL DEFAULT 1 CHECK (status IN (1, 2, 3, 4, 5)),        -- pending, sending, sent, failed, skipped
    scheduled_for timestamptz NOT NULL,
    attempts      integer NOT NULL DEFAULT 0,
    last_error    text NULL,
    message_id    uuid NULL,                                                           -- the e-mail this row went out in
    sent_at       timestamptz NULL,
    created_at    timestamptz NOT NULL
);
CREATE INDEX ix_outbox_due ON notification_outbox (scheduled_for) WHERE status = 1;
CREATE INDEX ix_outbox_user_sent ON notification_outbox (user_id, sent_at) WHERE status = 3;

-- ---------------------------------------------------------------- sales
-- When alert matching looked at a sale. Existing sales are not "new" any more.
ALTER TABLE sales ADD COLUMN alerts_processed_at timestamptz NULL;
UPDATE sales SET alerts_processed_at = now();
CREATE INDEX ix_sales_alerts_pending ON sales (published_at) WHERE alerts_processed_at IS NULL AND status = 3;

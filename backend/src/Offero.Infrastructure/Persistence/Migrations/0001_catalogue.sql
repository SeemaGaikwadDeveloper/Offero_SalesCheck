-- Offero schema v1: geography, catalogue and sales.
-- Applied by SqlMigrator in a single transaction. Never edit an applied script; add a new one.

CREATE EXTENSION IF NOT EXISTS postgis;
CREATE EXTENSION IF NOT EXISTS pg_trgm;

-- ---------------------------------------------------------------- geography
CREATE TABLE cities (
    id           uuid PRIMARY KEY,
    name         text NOT NULL,
    slug         text NOT NULL UNIQUE CHECK (slug ~ '^[a-z0-9-]+$'),
    state        text NOT NULL,
    country_code char(2) NOT NULL DEFAULT 'DE',
    centroid     geography(Point, 4326) NOT NULL,
    is_active    boolean NOT NULL DEFAULT false,
    created_at   timestamptz NOT NULL DEFAULT now(),
    updated_at   timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE postcodes (
    code       text PRIMARY KEY CHECK (code ~ '^[0-9]{5}$'),
    city_id    uuid NULL REFERENCES cities (id),
    centroid   geography(Point, 4326) NOT NULL,
    source     text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);

-- ---------------------------------------------------------------- catalogue
CREATE TABLE retailers (
    id          uuid PRIMARY KEY,
    name        text NOT NULL,
    slug        text NOT NULL UNIQUE CHECK (slug ~ '^[a-z0-9-]+$'),
    website_url text NULL,
    logo_url    text NULL,
    description text NULL,
    ships_to_de boolean NOT NULL DEFAULT true,
    status      integer NOT NULL DEFAULT 1 CHECK (status IN (1, 2)),          -- 1 active, 2 hidden
    is_sample   boolean NOT NULL DEFAULT false,
    created_at  timestamptz NOT NULL DEFAULT now(),
    updated_at  timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_retailers_name_trgm ON retailers USING gin (name gin_trgm_ops);

CREATE TABLE brands (
    id          uuid PRIMARY KEY,
    name        text NOT NULL,
    slug        text NOT NULL UNIQUE CHECK (slug ~ '^[a-z0-9-]+$'),
    website_url text NULL,
    is_sample   boolean NOT NULL DEFAULT false,
    created_at  timestamptz NOT NULL DEFAULT now(),
    updated_at  timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_brands_name_trgm ON brands USING gin (name gin_trgm_ops);

CREATE TABLE retailer_brands (
    retailer_id uuid NOT NULL REFERENCES retailers (id) ON DELETE CASCADE,
    brand_id    uuid NOT NULL REFERENCES brands (id) ON DELETE CASCADE,
    PRIMARY KEY (retailer_id, brand_id)
);

CREATE TABLE categories (
    id         uuid PRIMARY KEY,
    parent_id  uuid NULL REFERENCES categories (id),
    slug       text NOT NULL UNIQUE CHECK (slug ~ '^[a-z0-9-]+$'),
    name_de    text NOT NULL,
    name_en    text NOT NULL,
    sort_order integer NOT NULL DEFAULT 0,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE stores (
    id           uuid PRIMARY KEY,
    retailer_id  uuid NOT NULL REFERENCES retailers (id) ON DELETE CASCADE,
    name         text NOT NULL,
    street       text NOT NULL,
    house_number text NULL,
    postcode     text NOT NULL CHECK (postcode ~ '^[0-9]{5}$'),
    city_id      uuid NOT NULL REFERENCES cities (id),
    location     geography(Point, 4326) NOT NULL,
    phone        text NULL,
    status       integer NOT NULL DEFAULT 1 CHECK (status IN (1, 2, 3)),     -- 1 active, 2 closed, 3 hidden
    is_sample    boolean NOT NULL DEFAULT false,
    created_at   timestamptz NOT NULL DEFAULT now(),
    updated_at   timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_stores_location ON stores USING gist (location);
CREATE INDEX ix_stores_retailer ON stores (retailer_id);
CREATE INDEX ix_stores_city ON stores (city_id);

-- ---------------------------------------------------------------- sales
CREATE TABLE sales (
    id                    uuid PRIMARY KEY,
    retailer_id           uuid NOT NULL REFERENCES retailers (id) ON DELETE CASCADE,
    title                 text NOT NULL,
    description           text NULL,
    language              text NOT NULL DEFAULT 'de' CHECK (language IN ('de', 'en')),
    sale_type             integer NOT NULL CHECK (sale_type IN (1, 2, 3, 4, 99)),  -- seasonal, mid-season, clearance, flash, other
    channel               integer NOT NULL CHECK (channel IN (1, 2, 3)),           -- online, in-store, both
    discount_min_pct      integer NULL CHECK (discount_min_pct BETWEEN 0 AND 100),
    discount_max_pct      integer NULL CHECK (discount_max_pct BETWEEN 0 AND 100),
    discount_text         text NULL,
    starts_at             timestamptz NOT NULL,
    ends_at               timestamptz NULL,
    applies_to_all_stores boolean NOT NULL DEFAULT true,
    source_url            text NOT NULL CHECK (source_url ~* '^https?://'),
    data_source_id        uuid NULL,                                               -- FK added with data_sources (Phase 3)
    external_ref          text NULL,
    fingerprint           text NOT NULL,
    status                integer NOT NULL CHECK (status IN (1, 2, 3, 4, 5, 6)),
    last_checked_at       timestamptz NOT NULL,
    published_at          timestamptz NULL,
    published_by          uuid NULL,
    created_by            uuid NULL,
    is_sample             boolean NOT NULL DEFAULT false,
    created_at            timestamptz NOT NULL DEFAULT now(),
    updated_at            timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_sales_discount_range CHECK (discount_min_pct IS NULL OR discount_max_pct IS NULL OR discount_min_pct <= discount_max_pct),
    CONSTRAINT ck_sales_validity CHECK (ends_at IS NULL OR ends_at > starts_at)
);
CREATE UNIQUE INDEX ux_sales_source_ref ON sales (data_source_id, external_ref) WHERE external_ref IS NOT NULL;
CREATE INDEX ix_sales_visibility ON sales (status, starts_at, ends_at);
CREATE INDEX ix_sales_retailer ON sales (retailer_id);
CREATE INDEX ix_sales_fingerprint ON sales (fingerprint);
CREATE INDEX ix_sales_title_trgm ON sales USING gin (title gin_trgm_ops);

CREATE TABLE sale_translations (
    sale_id     uuid NOT NULL REFERENCES sales (id) ON DELETE CASCADE,
    locale      text NOT NULL CHECK (locale IN ('de', 'en')),
    title       text NOT NULL,
    description text NULL,
    PRIMARY KEY (sale_id, locale)
);

CREATE TABLE sale_stores (
    sale_id  uuid NOT NULL REFERENCES sales (id) ON DELETE CASCADE,
    store_id uuid NOT NULL REFERENCES stores (id) ON DELETE CASCADE,
    PRIMARY KEY (sale_id, store_id)
);
CREATE INDEX ix_sale_stores_store ON sale_stores (store_id);

CREATE TABLE sale_brands (
    sale_id  uuid NOT NULL REFERENCES sales (id) ON DELETE CASCADE,
    brand_id uuid NOT NULL REFERENCES brands (id) ON DELETE CASCADE,
    PRIMARY KEY (sale_id, brand_id)
);
CREATE INDEX ix_sale_brands_brand ON sale_brands (brand_id);

CREATE TABLE sale_categories (
    sale_id     uuid NOT NULL REFERENCES sales (id) ON DELETE CASCADE,
    category_id uuid NOT NULL REFERENCES categories (id) ON DELETE CASCADE,
    PRIMARY KEY (sale_id, category_id)
);
CREATE INDEX ix_sale_categories_category ON sale_categories (category_id);

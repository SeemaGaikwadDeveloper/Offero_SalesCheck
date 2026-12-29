# Offero – Fashion Sales Finder · Architecture & MVP Plan

> Status: **APPROVED 2026-12-27** · Brand: **Offero**
> Scope: fashion-only seasonal / clearance / mid-season / flash sales. Berlin first, Germany later.
> UX reference: location-based offers, retailer pages, digital flyers (KaufDa-style patterns).
> No KaufDa branding, content, design or data is reused.

---

## 1. Architecture overview

```
                ┌──────────────────────────────┐
   Browser ───▶ │ React + TS (Vite) SPA         │  de / en, mobile-first, Leaflet map
                └──────────────┬───────────────┘
                               │ same-origin /api (Vite proxy in dev)
                ┌──────────────▼───────────────┐
                │ Offero.Api  (ASP.NET Core 11) │  REST /api/v1, OpenAPI + Scalar UI
                │  Identity (cookie auth)       │  rate limiting, ProblemDetails
                └──────┬───────────────┬───────┘
                       │ EF Core       │ enqueue jobs
          ┌────────────▼───┐     ┌─────▼──────────────────────┐
          │ PostgreSQL 17  │◀────│ Offero.Worker (.NET Worker) │
          │ + PostGIS      │     │  Hangfire server            │
          │ + pg_trgm      │     │  connectors · dedup · expiry│
          │ + Hangfire tbls│     │  alert matching · email     │
          └────────────────┘     └─────┬──────────────────────┘
                                       │ SMTP (MailKit)
                                 ┌─────▼─────┐      ┌───────┐
                                 │ Mailpit   │      │  Seq  │ ◀── Serilog (API + Worker)
                                 │ (dev SMTP)│      │ (logs)│
                                 └───────────┘      └───────┘
```

### Clean Architecture layers

| Project | Responsibility | Depends on |
|---|---|---|
| `Offero.Domain` | Entities, value objects (Discount, Validity, GeoPoint), enums, domain rules (status transitions, expiry) | – |
| `Offero.Application` | Use cases (commands/queries), DTOs, validators (FluentValidation), interfaces (`IAppDbContext`, `IEmailSender`, `IGeocoder`, `IClock`) | Domain |
| `Offero.Connectors.Abstractions` | `ISaleConnector`, `ConnectorContext`, `RawSaleItem`, connector metadata/capabilities | Domain |
| `Offero.Connectors` | Concrete connectors (MVP: affiliate feed; later: newsletter, official API, compliant scraper) | Abstractions |
| `Offero.Infrastructure` | EF Core + Npgsql + NetTopologySuite, Identity stores, MailKit, Hangfire storage, robots.txt checker, geocoding | Application |
| `Offero.Api` | HTTP endpoints (Minimal APIs grouped per feature), auth, rate limiting, OpenAPI | Application, Infrastructure |
| `Offero.Worker` | Hangfire server, recurring jobs, import pipeline host | Application, Infrastructure, Connectors |

### Key technology choices

| Concern | Choice | Why |
|---|---|---|
| Jobs | **Hangfire** + `Hangfire.PostgreSql` | Built-in dashboard (useful for admins), retries, recurring cron jobs, uses the same DB |
| Geo | PostGIS `geography(Point,4326)`, GIST index, `ST_DWithin`, NetTopologySuite | Accurate metre-based radius search |
| Text search | `pg_trgm` + `tsvector` (simple + german config) | Fuzzy brand/store search and duplicate detection without extra services |
| Auth | ASP.NET Core Identity, **HttpOnly SameSite cookie** + antiforgery | SPA is same-origin; avoids tokens in JS storage |
| Validation | FluentValidation, RFC 7807 ProblemDetails | Consistent errors |
| API docs | `Microsoft.AspNetCore.OpenApi` (built-in) + Scalar UI; TS client generated with `openapi-typescript` | Typed frontend contracts |
| Email | MailKit over SMTP; Mailpit locally | Swappable for Azure Communication Services later |
| Logs | Serilog → console + Seq; OpenTelemetry hooks | Azure Monitor-ready later |
| Frontend | React 19, TS, Vite, React Router, TanStack Query, react-i18next, Tailwind CSS, react-leaflet | Mobile-first, fast, own visual identity |
| Maps | Leaflet + OpenStreetMap tiles (dev) | Production needs a tile provider that permits the traffic (OSM tile policy) |
| Tests | xUnit, FluentAssertions-free assertions (Shouldly), NSubstitute, Testcontainers (postgis image), WebApplicationFactory; Vitest + React Testing Library | Real DB in integration tests |

### Azure-readiness (design only, no infra code yet)
- All config via `IOptions<>` + env vars → maps to App Configuration / Key Vault later.
- Stateless API and Worker containers → Azure Container Apps.
- `IEmailSender`, `IFileStorage` (flyer images) abstractions → ACS Email, Blob Storage.
- PostgreSQL Flexible Server supports PostGIS and pg_trgm.

---

## 2. Domain model concepts

- **Retailer** – the company/chain (e.g. a department store chain). Has stores, sales, a retailer page.
- **Store** – a physical location with address + geo point.
- **Brand** – a fashion label. A sale can feature brands; retailers carry brands.
- **Sale** – a *campaign*, not a single product: "Mid-season sale, up to 50 % on women's knitwear, until 12 Jan".
  - `SaleType`: `Seasonal`, `MidSeason`, `Clearance`, `Flash`, `Other`
  - `Channel`: `Online`, `InStore`, `Both`
  - `Status`: `Draft → PendingReview → Published → Expired`, plus `Rejected`, `Removed`
  - Always carries `SourceUrl`, `DataSourceId`, `LastCheckedAt`, `IsSample`.
- **DataSource** – a configured connector instance (type + config + schedule + compliance flags).
- **ImportRun** – one execution of a data source, with counts and errors.

**No invented data rule:** every non-manual sale must trace back to an `ImportRun` + raw payload; manual sales record the admin who entered them and require a source URL. Sample data is seeded only in `Development`, has `IsSample = true`, uses fictional retailer names, and is shown with a visible "Sample data" badge. A startup guard refuses to run in `Production` if sample rows exist.

---

## 3. Database schema (PostgreSQL + PostGIS)

Conventions: snake_case, `uuid` PKs (v7, time-ordered), `timestamptz` everywhere (UTC), `created_at`/`updated_at` on all tables, `xmin` as concurrency token.

### Geography
```sql
cities        (id, name, slug UNIQUE, state, country_code 'DE', centroid geography(Point,4326),
               is_active bool)                                   -- MVP: only Berlin active
postcodes     (code char(5) PK, city_id FK, centroid geography(Point,4326))   -- GIST(centroid)
```

### Catalogue
```sql
retailers     (id, name, slug UNIQUE, website_url, logo_url, description, ships_to_de bool,
               status [active|hidden], is_sample)
brands        (id, name, slug UNIQUE, website_url, is_sample)
retailer_brands (retailer_id, brand_id)  PK(both)
categories    (id, parent_id NULL FK, slug UNIQUE, name_de, name_en, sort_order)
               -- women, men, kids, shoes, accessories, sportswear, outdoor, lingerie, bags…
stores        (id, retailer_id FK, name, street, house_number, postcode FK, city_id FK,
               location geography(Point,4326) NOT NULL, phone, opening_hours jsonb,
               status [active|closed|hidden], is_sample)
               -- GIST(location), INDEX(retailer_id), INDEX(city_id)
```

### Sales
```sql
sales (
  id, retailer_id FK,
  title, description, language char(2),            -- original language of source text
  sale_type        [seasonal|mid_season|clearance|flash|other],
  channel          [online|in_store|both],
  discount_min_pct smallint NULL CHECK 0..100,
  discount_max_pct smallint NULL CHECK 0..100,      -- "up to 50 %" → max=50
  discount_text    text NULL,                        -- raw text, e.g. "2nd item -30 %"
  starts_at timestamptz, ends_at timestamptz NULL,   -- NULL = "while stocks last"
  applies_to_all_stores bool DEFAULT true,
  source_url text NOT NULL, data_source_id FK NULL, external_ref text NULL,
  fingerprint char(64) NOT NULL,                     -- SHA-256 of normalised key fields
  status [draft|pending_review|published|rejected|expired|removed],
  last_checked_at timestamptz, published_at, published_by FK users NULL,
  created_by FK users NULL, is_sample bool,
  search_vector tsvector GENERATED
)
-- UNIQUE(data_source_id, external_ref) WHERE external_ref IS NOT NULL
-- INDEX(status, ends_at), INDEX(retailer_id), GIN(search_vector), GIN(title gin_trgm_ops)

sale_translations (sale_id, locale ['de'|'en'], title, description)  PK(sale_id, locale)
sale_stores       (sale_id, store_id)      -- used only when applies_to_all_stores = false
sale_brands       (sale_id, brand_id)
sale_categories   (sale_id, category_id)
sale_assets       (id, sale_id, kind [image|flyer_page|pdf], url, sort_order)  -- flyers, post-MVP UI
duplicate_candidates (id, sale_id, candidate_of_sale_id, score real,
                      status [open|merged|dismissed], resolved_by, resolved_at)
```

### Data collection
```sql
data_sources (
  id, name, connector_type text,                      -- 'affiliate-feed', 'manual', 'newsletter', 'scraper', 'api'
  retailer_id FK NULL, config jsonb (secrets referenced by key, never stored inline),
  schedule_cron text, is_enabled bool,
  terms_reviewed_at, terms_reviewed_by, terms_notes,  -- required before scraper/API sources can run
  respects_robots_txt bool, min_request_interval_ms int,
  auto_publish bool DEFAULT false,                    -- false → imports land in pending_review
  last_run_at, last_success_at
)
import_runs   (id, data_source_id FK, trigger [schedule|manual], started_at, finished_at,
               status [running|succeeded|partial|failed],
               items_seen, items_created, items_updated, items_unchanged,
               items_duplicate, items_expired, items_failed)
import_items  (id, import_run_id FK, external_ref, payload jsonb, payload_hash,
               outcome [created|updated|unchanged|duplicate|failed], sale_id FK NULL)
import_errors (id, import_run_id FK, import_item_id NULL, severity [warning|error],
               code, message, details jsonb, created_at)
```

### Users, preferences, GDPR
```sql
-- ASP.NET Identity tables (asp_net_users, roles, user_roles, …) with extra user columns:
--   display_name, preferred_locale, home_postcode, home_location geography NULL,
--   default_radius_km, deleted_at NULL
-- Roles: Admin, Editor (editor = enter/edit sales; admin = approve, sources, users)

favourite_retailers (user_id, retailer_id)  PK
favourite_brands    (user_id, brand_id)     PK
favourite_stores    (user_id, store_id)     PK

alert_preferences (
  user_id PK FK,
  email_enabled bool, push_enabled bool,
  notify_new_sales bool, notify_ending_soon bool, ending_soon_hours int DEFAULT 24,
  frequency [instant|daily_digest], digest_hour_local smallint,
  min_discount_pct smallint NULL, radius_km int NULL, include_online bool,
  category_ids uuid[], sale_types text[],
  max_emails_per_day smallint DEFAULT 5
)

consents (id, user_id FK, purpose [email_alerts|web_push|marketing],
          granted bool, policy_version text, source [signup|settings|double_opt_in],
          ip_hash char(64), user_agent text, created_at)     -- append-only history
email_optin_tokens (id, user_id, purpose, token_hash, expires_at, confirmed_at)
push_subscriptions (id, user_id, endpoint UNIQUE, p256dh, auth, created_at)   -- post-MVP use

notification_outbox (
  id, user_id FK, channel [email|push], kind [new_sale|ending_soon|digest|optin|account],
  sale_ids uuid[], dedupe_key text UNIQUE,              -- e.g. "new_sale:{user}:{sale}"
  payload jsonb, status [pending|sending|sent|failed|skipped],
  scheduled_for, attempts, last_error, sent_at
)

audit_log (id, actor_user_id, action, entity_type, entity_id, changes jsonb, at)
```

**Deletion:** `DELETE /me` hard-deletes favourites, preferences, push subscriptions, tokens, outbox rows; consents are kept for the legally required proof period but de-linked (user_id → NULL, keep pseudonymous id + timestamps); the Identity user is deleted. Audit entries referencing the user are pseudonymised.

---

## 4. REST API (`/api/v1`, OpenAPI at `/openapi/v1.json`, UI at `/scalar`)

### Public
| Method | Path | Notes |
|---|---|---|
| GET | `/sales` | Search. Query: `city`, `postcode`, `lat`,`lng`, `radiusKm` (1–50, default 5), `q`, `saleTypes[]`, `channel`, `retailerIds[]`, `brandIds[]`, `storeIds[]`, `categoryIds[]`, `minDiscount`, `endsBefore`, `activeOn`, `sort` (`ending_soon`\|`discount`\|`newest`\|`distance`), `page`, `pageSize` (≤50). Returns items with nearest-store distance + **facet counts** |
| GET | `/sales/{id}` | Detail: discount, validity, channel, source link, last-checked, stores, brands, categories, sample flag |
| GET | `/retailers` · `/retailers/{slug}` | Retailer page data |
| GET | `/retailers/{slug}/stores` · `/retailers/{slug}/sales` | |
| GET | `/stores` | Geo query: `lat`,`lng`,`radiusKm`, `retailerId` |
| GET | `/stores/{id}` | Address, location, opening hours, active sales |
| GET | `/brands` · `/categories` · `/cities` | Reference data (cached, ETag) |
| GET | `/geo/postcodes/{code}` | Postcode → centroid (for "search by PLZ") |

### Auth & account (cookie-based)
| Method | Path |
|---|---|
| POST | `/auth/register` · `/auth/login` · `/auth/logout` |
| POST | `/auth/confirm-email` · `/auth/resend-confirmation` |
| POST | `/auth/forgot-password` · `/auth/reset-password` |
| GET | `/auth/antiforgery` (issues XSRF token) |
| GET / PATCH | `/me` |
| GET | `/me/export` (GDPR data export, JSON) |
| DELETE | `/me` (account + data deletion, requires password re-entry) |
| GET | `/me/favourites` |
| PUT / DELETE | `/me/favourites/retailers/{id}` · `/brands/{id}` · `/stores/{id}` |
| GET / PUT | `/me/alerts` |
| GET | `/me/consents` · POST `/me/consents` (grant/withdraw; email grant triggers double opt-in) |
| POST | `/notifications/optin/confirm` (token from double opt-in email) |
| GET / POST | `/notifications/unsubscribe?token=` (signed token; POST supports RFC 8058 one-click `List-Unsubscribe-Post`) |
| POST / DELETE | `/me/push-subscriptions` *(post-MVP)* |

### Admin (`Admin`/`Editor` roles)
| Method | Path |
|---|---|
| GET / POST | `/admin/sales` (filter by status, source, retailer, sample) |
| GET / PUT / DELETE | `/admin/sales/{id}` (DELETE = status `removed`) |
| POST | `/admin/sales/{id}/submit` · `/approve` · `/reject` · `/unpublish` |
| GET | `/admin/duplicates` · POST `/admin/duplicates/{id}/merge` · `/dismiss` |
| CRUD | `/admin/retailers` · `/admin/stores` (address → geocode) · `/admin/brands` · `/admin/categories` |
| CRUD | `/admin/data-sources` · POST `/admin/data-sources/{id}/run` · `/enable` · `/disable` |
| GET | `/admin/connectors` (registered connector types + config JSON schema) |
| GET | `/admin/import-runs` · `/admin/import-runs/{id}` · `/admin/import-runs/{id}/errors` · `/items` |
| GET | `/admin/audit-log` |
| — | Hangfire dashboard at `/admin/jobs` (Admin role only, read-only for Editor) |

### Ops
`GET /health/live`, `GET /health/ready` (DB + PostGIS check).

### Cross-cutting
- Rate limiting (built-in middleware): `public` 120 req/min/IP sliding window; `auth` 10 req/min/IP; `admin` 300 req/min/user; 429 with `Retry-After`.
- Validation errors → 400 ProblemDetails with field errors; concurrency conflicts → 409.
- Pagination: `page`/`pageSize`, response `{ items, page, pageSize, total, facets? }`.
- `Accept-Language` (de/en) selects translated sale text + category names; falls back to original.

---

## 5. Data collection pipeline

```csharp
public interface ISaleConnector
{
    string Type { get; }                                  // "affiliate-feed"
    ConnectorCapabilities Capabilities { get; }           // RequiresTermsReview, UsesHttp, …
    JsonSchema ConfigSchema { get; }                      // drives admin UI form
    IAsyncEnumerable<RawSaleItem> FetchAsync(ConnectorContext ctx, CancellationToken ct);
}
```

Pipeline (one Hangfire job per DataSource, cron from `schedule_cron`):
1. **Pre-flight compliance gate** – disabled sources skip; sources needing terms review refuse to run without `terms_reviewed_at`; HTTP connectors go through a shared `PoliteHttpClient` (robots.txt check with cache, identifying User-Agent, per-host min interval, backoff on 429/5xx).
2. **Fetch** → `RawSaleItem`s stored in `import_items` with payload hash (unchanged payload → `unchanged`, only `last_checked_at` bumped).
3. **Normalise** → map to sale draft (sale type keywords de/en, discount parsing "bis zu 50 %", "-30%", dates in Europe/Berlin → UTC, retailer/brand resolution by alias table).
4. **Validate** (FluentValidation); failures → `import_errors`, item `failed`.
5. **Deduplicate**
   - exact: `(data_source_id, external_ref)` or `fingerprint` = SHA-256(retailer + normalised title + sale_type + start date bucket) → update existing.
   - fuzzy: same retailer, overlapping validity, `similarity(title) > 0.6` (pg_trgm) → create + open `duplicate_candidates` for review.
6. **Persist** as `pending_review` (or `published` if `auto_publish` and source is trusted).
7. **Publish event** → enqueue alert matching.

Recurring jobs: `ExpireSales` (every 15 min: `ends_at < now` → `expired`; sales not seen by their source for N runs → flagged), `MatchEndingSoon` (hourly), `SendDigest` (hourly, per user's digest hour), `DispatchOutbox` (every minute), `PurgeExpiredTokens` (daily), `PurgeOldImportItems` (daily, retain 90 days).

### Connectors roadmap
| Connector | Phase | Notes |
|---|---|---|
| Manual entry | MVP (admin UI) | Source URL mandatory |
| **Affiliate product feed** (CSV/XML, Awin-style columns) | **MVP automated connector** | Product-level rows with `price`/`old_price` are **aggregated** into a retailer sale campaign only when the feed itself marks a sale/promotion, or ≥ N products are discounted; the sale states "derived from retailer product feed". Dev uses a local, clearly labelled sample feed file. A real publisher account + per-advertiser approval is needed for live data. |
| CSV bulk import (admin upload) | Post-MVP | |
| Retailer newsletter (IMAP mailbox, rule-based parser → always `pending_review`) | Post-MVP | Subscribe with a dedicated mailbox |
| Official retailer / partner APIs | Post-MVP | Per-partner adapter |
| Compliant web scraper (AngleSharp) | Post-MVP | Only with recorded terms review + robots.txt allow; per-site selector config |

---

## 6. Notifications

- **Triggers:** sale published (new), sale ending within `ending_soon_hours`.
- **Matching:** user has a favourite retailer/brand/store linked to the sale **and** (sale is online & `include_online`) **or** a store of the sale lies within user radius of `home_location` (`ST_DWithin`) **and** prefs filters (min discount, categories, sale types) pass.
- **Gates:** email confirmed + active `email_alerts` consent (double opt-in confirmed) + `email_enabled` + daily cap.
- **Delivery:** rows in `notification_outbox` with unique `dedupe_key` (idempotent), sent by `DispatchOutbox` with retry/backoff; instant or daily digest.
- **Email content:** de/en Razor-free templates (Scriban or simple HTML templates), `List-Unsubscribe` + `List-Unsubscribe-Post` headers, footer unsubscribe link, link to preferences.
- **Web push (post-MVP):** VAPID via `WebPush` library, service worker, separate `web_push` consent.

---

## 7. Security & GDPR checklist

- Identity: password policy, lockout, email confirmation required before alerts, password re-entry for deletion.
- Cookies: `HttpOnly`, `Secure`, `SameSite=Strict`; antiforgery header for unsafe methods.
- Authorisation policies per endpoint group; admin audit log on every write.
- Input validation on every command; parameterised queries only (EF Core); output encoding in React.
- Secrets via env / user-secrets; nothing in repo; `.env.example` only.
- Security headers (CSP, HSTS in prod, X-Content-Type-Options, Referrer-Policy).
- GDPR: purpose-specific consent records with policy version; double opt-in; one-click unsubscribe; data export; deletion; IP stored only as salted hash; privacy policy & imprint pages (content to be provided by you/legal); no third-party trackers in MVP; log retention limits; OSM/feeds attribution page.

---

## 8. Folder structure

```
Offero repo root (folder: Dealer)/
├─ docker-compose.yml          # postgis, api, worker, frontend, mailpit, seq
├─ .env.example
├─ README.md                   # setup & run instructions
├─ docs/                       # ARCHITECTURE.md, ADRs, connector guide
├─ sample-data/                # ⚠ SAMPLE ONLY – fictional retailers, never real offers
│  ├─ feeds/sample-affiliate-feed.csv
│  └─ seed/berlin-sample.json
├─ backend/
│  ├─ Offero.slnx
│  ├─ Directory.Build.props    # net10.0, nullable, warnings as errors, analyzers
│  ├─ Directory.Packages.props # central package versions
│  ├─ src/
│  │  ├─ Offero.Domain/            Entities/ ValueObjects/ Enums/ Events/
│  │  ├─ Offero.Application/       Sales/ Stores/ Retailers/ Accounts/ Alerts/ Admin/ Imports/
│  │  │                            (each: Commands, Queries, Dtos, Validators)  Abstractions/
│  │  ├─ Offero.Connectors.Abstractions/
│  │  ├─ Offero.Connectors/        AffiliateFeed/  Manual/  (Newsletter/ Scraper/ later)
│  │  ├─ Offero.Infrastructure/    Persistence/ (DbContext, Configurations, Migrations, Seed)
│  │  │                            Identity/ Email/ Geo/ Http/ (PoliteHttpClient, Robots) Jobs/
│  │  ├─ Offero.Api/               Endpoints/ (Public, Account, Admin) Auth/ RateLimiting/ Program.cs
│  │  └─ Offero.Worker/            Jobs/ (ImportJob, ExpireSalesJob, Alert jobs) Program.cs
│  └─ tests/
│     ├─ Offero.Domain.Tests/
│     ├─ Offero.Application.Tests/
│     ├─ Offero.Connectors.Tests/      # feed parsing, discount parsing, dedup
│     └─ Offero.Api.IntegrationTests/  # Testcontainers PostGIS + WebApplicationFactory
└─ frontend/
   ├─ package.json · vite.config.ts · tsconfig.json · tailwind config
   └─ src/
      ├─ app/            # router, providers, layout
      ├─ api/            # generated OpenAPI types + fetch client + TanStack Query hooks
      ├─ features/
      │  ├─ sales/       # list, filters, detail
      │  ├─ stores/      # store page, map
      │  ├─ retailers/
      │  ├─ account/     # login, register, favourites, alerts, privacy
      │  └─ admin/       # sales, approval queue, duplicates, data sources, import logs
      ├─ components/     # design system primitives (own identity)
      ├─ i18n/           # de.json, en.json
      └─ test/
```

---

## 9. Phased MVP plan

MVP = Berlin only · sale listing & filtering · admin entry · one automated connector · email alerts.

| Phase | Deliverable | Done when |
|---|---|---|
| **0 · Foundations** | Repo skeleton, `docker compose up` brings up PostGIS, Mailpit, Seq, API, Worker, frontend; solution + test projects; Serilog; health checks; OpenAPI/Scalar; Vite shell with de/en switch, layout, routing | `docker compose up` → app shell at :5173, API docs at :8080/scalar, health green, CI-less `dotnet test` passes |
| **1 · Catalogue & browse** | Domain + EF schema + migrations; Berlin city/postcode/category seed; **labelled sample data**; public endpoints (sales search with geo/radius + facets, sale detail, retailers, stores); UI: listing with filters, location (geolocation / PLZ / city), sort, sale detail, retailer page, store page with map | Can search Berlin sample sales by PLZ + radius and every filter; integration tests on search |
| **2 · Admin & identity** | Identity (cookie), roles, seeded admin user (dev); admin CRUD for retailers/stores/brands/sales; review/approve workflow; geocoding of store addresses; audit log; admin UI | Editor enters a sale → Admin approves → appears publicly |
| **3 · Ingestion** | Hangfire in Worker; connector framework + compliance gate; **affiliate feed connector** against the sample feed; normalisation, discount parsing, dedup (exact + fuzzy), duplicate review UI; expiry job; data-source management + import logs/errors UI | Scheduled run imports sample feed into review queue; re-run is idempotent; expired sales disappear |
| **4 · Accounts & email alerts** | Registration, email confirmation, favourites, alert preferences, consent + double opt-in, matching (new + ending soon), outbox + MailKit, digest, unsubscribe (one-click), data export & deletion | Favourite a retailer → approve a matching sale → email in Mailpit with working unsubscribe |
| *MVP complete* | | |
| 5 · Web push | VAPID, service worker, push consent, push channel in outbox | |
| 6 · More connectors | CSV upload, newsletter mailbox, partner APIs, compliant scraper | |
| 7 · Digital flyers | Flyer/asset upload, flyer viewer on sale & retailer pages | |
| 8 · Germany | All PLZ/cities import, city landing pages, per-city admin scoping | |
| 9 · Azure readiness docs | Config mapping, Blob/ACS adapters, Container Apps notes (still no IaC unless requested) | |

Each phase ships: complete runnable code, migrations, tests, updated README with setup steps.

---

## 10. Decisions (approved 2026-12-27)

1. **Automated MVP connector:** affiliate product feed (Awin-style CSV) against a local sample feed; live use pending a publisher account.
2. **Hangfire** with PostgreSQL storage for background jobs.
3. **Cookie auth** (HttpOnly, SameSite, antiforgery) for the same-origin SPA.
4. **Sales are campaigns**; product feeds are aggregated into campaigns.
5. **Map tiles:** OSM tiles for local dev only; pick a production tile provider before launch.
6. **Brand and namespaces: Offero** (`Offero.*` projects).

## 11. Phase 0 notes

- PostgreSQL image is built from the official multi-arch `postgres:17-bookworm` + PGDG PostGIS packages (`docker/postgres`) so it runs natively on Apple Silicon; the same image is used by integration tests.
- `Offero.Infrastructure` references the ASP.NET Core shared framework, so the worker also runs on the `aspnet` runtime image.

## 12. Phase 1 notes

- **Schema ownership:** EF Core is used for data access only. The schema is defined in versioned SQL scripts (`Persistence/Migrations/*.sql`, embedded resources) applied by `SqlMigrator` under a PostgreSQL advisory lock, tracked in `schema_migrations`. Reason: exact control over PostGIS types, GiST/trigram indexes and CHECK constraints, and no dependency on the `dotnet-ef` tool. Integration tests verify the EF model against the real schema.
- Enums are stored as integers (with CHECK constraints) and exposed in the API as camelCase strings (`midSeason`, `inStore`).
- **Search semantics:** in-store sales match when a participating active store lies within the radius (or anywhere in the city for city-wide searches). Online sales from retailers that ship to Germany are included unless `includeOnline=false` or `channel=inStore`. Distance = nearest participating store. Facets are computed over the filtered result set (disjunctive facets later).
- **Postcodes:** looked up in `postcodes`; misses go to Nominatim (rate-limited, cached). The table stays a cache until a licensed full PLZ import (Phase 8).
- `Offero.Domain` references NetTopologySuite for `Point` (pure library, no infrastructure dependency).
- Deferred from the plan: `tsvector` full-text search (ILIKE + trigram indexes for now), store opening hours.

## 13. Runtime version change (2026-12-28)

Moved from .NET 10 (LTS) to **.NET 11** (STS, released 2026-11-10) at the product owner's request: `net11.0`, SDK 11.0.1xx, Microsoft/EF Core/Npgsql packages 11.0.0, Docker images `sdk:11.0` / `aspnet:11.0`. Support ends November 2028, the same as .NET 10 LTS. ASP.NET Core 11 emits OpenAPI 3.2 documents by default.

## 14. Phase 2 notes

- **Identity:** ASP.NET Core Identity (schema version 1) on tables `users`, `roles`, `user_roles`, … created by `0003_identity_and_audit.sql`. Roles `Admin` and `Editor` are reference data. Cookie auth (`offero.auth`, HttpOnly, SameSite=Strict, 8 h sliding); the API returns 401/403 instead of redirects. Lockout: 5 failures → 15 min. Passwords ≥ 12 chars with upper/lower/digit.
- **CSRF:** `AntiforgeryValidationFilter` validates `X-XSRF-TOKEN` on all unsafe auth and admin requests; the SPA fetches the token from `/auth/antiforgery` and refreshes it after login/logout.
- **Permissions:** `staff` policy (Admin or Editor) for `/admin`; `admin` policy for approve/reject/unpublish/remove, deletes and the audit log. Editors' edits to a published sale move it back to review.
- **Workflow:** Draft → PendingReview → Published; PendingReview → Rejected (with note) → resubmit; Published → Draft (unpublish); any → Removed (kept, never hard-deleted). Approval of an already-ended sale is refused. Manual sales set `last_checked_at` to the time of entry/edit.
- **Audit:** `OfferoDbContext` turns every catalogue change into `audit_log` rows (actor, action, table, key, JSON diff) in the same transaction. Identity bookkeeping, the postcode cache and sample seeding are excluded.
- **Geocoding:** store addresses use Nominatim structured search (shared 1 req/s throttle with postcode lookups); without a result the editor enters coordinates.
- **Dev accounts:** `StaffSeed:Users` in `appsettings.Development.json`, Development only. Production bootstrap of the first admin is part of the Azure-readiness phase.
- Deferred: optimistic concurrency (`xmin`) on edits, category management UI (categories remain reference data), user management UI.

## 15. Phase 3 notes

- **Jobs:** Hangfire 1.8 with PostgreSQL storage (schema `hangfire`, created by Hangfire.PostgreSql 1.21). The **worker** runs the server; the **API** only enqueues and serves the dashboard at `/hangfire` (Admin role, proxied by Vite). Recurring jobs: `sales:expire` (every 15 min), `imports:sync-schedules` (every 5 min, safety net) and one `import:<sourceId>` per enabled data source with a cron (Europe/Berlin). Schedules are re-synced on every data source change. Imports never retry automatically; a run already in progress for the same source is refused (409). The worker waits for the API's migrations instead of migrating itself.
- **Schema (`0004_data_sources_and_imports.sql`):** `data_sources` (connector type, retailer, JSON configuration, cron, enabled, auto-publish, expire-when-missing, terms review, last run/success), `import_runs` (status + counts), `import_items` (raw payload as jsonb + SHA-256 hash, outcome, sale), `import_errors`, `duplicate_candidates`; FK `sales.data_source_id → data_sources` (SET NULL); the unique `(data_source_id, external_ref)` index now ignores expired sales so a returning campaign becomes a new sale.
- **Connector contract:** `ISaleConnector` yields `RawSaleItem`s — the source payload plus a normalised `SaleCandidate` (or a problem text). `ValidateConfiguration` checks settings before saving and before every run. Capabilities drive the pipeline: `RequiresTermsReview` → **compliance gate** (no run until an admin records the review, with notes), `AlwaysReview` → never auto-published.
- **Affiliate feed connector:** file (restricted to `Imports:FeedDirectory`, no absolute paths or `..`), https URL, or a named secret. RFC 4180 CSV with delimiter detection, gzip, 200 MB limit. Products must be in stock, in EUR, not ended and ≥ `minDiscountPct` (default 10 %); discounts above 90 % are treated as feed errors. ≥ `minDiscountedProducts` (default 3) → one campaign: discount range, validity dates and brands from the feed, title from the retailer's promotion text (else a template), sale type from config or keywords, categories by keyword. No discounted products → no item → the campaign sale expires.
- **Pipeline:** compliance gate → validate config → fetch → per item: validate → match `(source, external_ref)` (rejected/removed sales are never revived; unchanged payload hash only touches `last_checked_at`; changes to a published sale go back to review unless the source auto-publishes) → exact duplicate (fingerprint) → skip → fuzzy duplicate (`pg_trgm` similarity ≥ 0.6, same retailer, overlapping dates) → create and flag for review → expire this source's sales that were not delivered. Per-item failures make the run *partial*; fetch/config/compliance problems make it *failed*. Audit entries name the actor `import:<source>` / `job:expiry`; bookkeeping columns (`last_checked_at`, `last_run_at`, …) are not audited.
- **Duplicate review:** staff can dismiss a pair; admins merge by choosing the sale to keep (the other is removed, related open pairs are closed).
- **Expiry:** published and still-unreviewed sales whose `ends_at` has passed become *expired* (new transition PendingReview → Expired).
- **Sample data:** `sample-feeds/nordlicht-sample.csv` (bundled, `SAMPLE-` ids, example.com links) and the sample data source "Nordlicht Mode – Beispiel-Feed (SAMPLE)" (fixed id, terms review recorded as "fictional").
- Deferred: newsletter and partner-API connectors, robots.txt-aware HTTP client for scrapers (capability exists, no scraper yet), per-product deals, retention clean-up of old `import_items`.

## 16. Phase 4 notes

- **Schema (`0005_accounts_and_alerts.sql`):** `favourite_retailers/brands/stores`, `alert_preferences` (one row per user; home postcode → geography point, radius, include online, category ids `uuid[]`, sale types `integer[]`, frequency instant/daily digest with Berlin hour, ending-soon hours, daily cap), `consents` (append-only; `user_id` SET NULL on deletion, pseudonymous `subject_id`, policy version, source, keyed IP hash, user agent), `email_optin_tokens` (hash only, 48 h), `notification_outbox` (one row per account mail or per user × sale × kind, unique `dedupe_key`), `sales.alerts_processed_at` (set for all existing sales). Home location and user extras live in `alert_preferences`, not on `users`.
- **Accounts:** consumers are Identity users without a role. Registration answers `202` for new and known addresses alike (password rules are checked first in both cases) and e-mails a confirmation link; sign-in requires a confirmed address (`403 emailNotConfirmed`, password checked first). The confirmation link signs the user in. Reset links: Identity tokens, base64url in links, valid one day.
- **Consent:** granting e-mail alerts only sends the double opt-in mail; the consent record is written when the link is clicked (`source = doubleOptIn`). Withdrawal (settings, unsubscribe link, account deletion) is an extra record and skips pending alert items. Sending requires: confirmed e-mail, latest consent = grant, e-mails switched on.
- **Matching (`AlertMatchingJob`):** one SQL statement per batch inserts outbox items with `ON CONFLICT (dedupe_key) DO NOTHING`. A user matches when a favourite fits (retailer, a brand of the sale, or a followed store where it is valid), filters pass (min discount, types, categories) and the sale is reachable (online if wanted, a followed store, or a store within the radius of the home postcode; no postcode = any store). "New" = sales that became visible and were published/started within 48 h; "ending soon" = within the user's hours. Runs every 5 min and right after an approval (or an auto-published import).
- **Dispatch (`OutboxDispatchJob`):** claims due rows with `FOR UPDATE SKIP LOCKED`; account mails one by one (the payload with the token link is cleared after sending); alert items of one user are combined into one e-mail. Gates are re-checked at send time, sales that are no longer visible are skipped, the daily cap moves surplus to the next day's digest hour, failures retry after 2/4/8/16 min and fail after 5 attempts. Rows stuck in "sending" for 15 min are released.
- **E-mails:** MailKit over SMTP (Mailpit in development); German/English HTML + text from `EmailComposer` (all values HTML-encoded). Alert mails carry `List-Unsubscribe` (one-click POST URL) and `List-Unsubscribe-Post: List-Unsubscribe=One-Click`, plus footer links to the settings and the unsubscribe page. Unsubscribe tokens are HMAC-signed with `Notifications:TokenSigningKey` (works in API and worker without a shared Data Protection key ring) and do not expire – they can only turn e-mails off.
- **GDPR:** export (`GET /me/export`, JSON file with account, favourites, preferences, consents, notification log); deletion (`DELETE /me`, password required, staff excluded) records a withdrawal, removes the e-mail from audit entries, deletes the user (favourites, preferences, tokens, outbox cascade) and keeps consents de-linked. Account data is not written to the catalogue audit log. Privacy page is a factual draft until the operator provides the final text.
- **Frontend:** register, confirm, forgot/reset password, account page (alerts + consent state, favourites, profile, export, deletion), opt-in and unsubscribe pages (unsubscribe needs a click, because mail scanners open links), "Follow" buttons on retailer, store and sale pages. Sign-in page is shared by consumers and staff.
- Deferred: web push (Phase 5), changing the e-mail address, admin user management, Data Protection key persistence (Azure readiness).

## 17. Secrets (before publishing)

- No secret in the repository: database password, e-mail signing key and staff passwords come only from `.env` (Docker Compose, required with `${VAR:?}`) or .NET user secrets (`dotnet run`), both generated per machine by `scripts/setup-dev.sh` / `setup-dev.ps1`. The built-in development signing key and the connection strings in `appsettings*.json` were removed; API and worker fail at start-up without them.
- Staff seeding takes e-mail/role from `appsettings.Development.json` and the password from `StaffSeed:Users:N:Password`; accounts without a password are skipped with a warning.
- Integration tests set their own throw-away key and staff passwords in `OfferoApiFactory`.
- All Compose ports are bound to 127.0.0.1. Licence: MIT.


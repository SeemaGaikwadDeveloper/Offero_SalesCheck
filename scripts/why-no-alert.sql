-- Why did a user not get a sale alert?  Usage (from the repo root):
--   docker compose exec -T db psql -U offero -d offero -v email="'TestFirstUser@offero.com'" < scripts/why-no-alert.sql

\echo '--- 1. Account: must exist and be confirmed'
SELECT id, email, email_confirmed FROM users WHERE lower(email) = lower(:email);

\echo '--- 2. Latest consent: granted must be t'
SELECT c.granted, c.source, c.created_at
FROM consents c JOIN users u ON u.id = c.user_id
WHERE lower(u.email) = lower(:email) ORDER BY c.created_at DESC LIMIT 1;

\echo '--- 3. Alert settings (frequency 1 = instant, 2 = daily digest; filters can exclude a sale)'
SELECT p.email_enabled, p.notify_new_sales, p.notify_ending_soon, p.frequency, p.digest_hour, p.min_discount_pct,
       p.home_postcode, p.radius_km, p.include_online, p.sale_types, p.category_ids, p.max_emails_per_day
FROM alert_preferences p JOIN users u ON u.id = p.user_id WHERE lower(u.email) = lower(:email);

\echo '--- 4. Followed retailers / brands / stores: alerts are only about these'
SELECT 'retailer' AS kind, r.name FROM favourite_retailers f JOIN retailers r ON r.id = f.retailer_id JOIN users u ON u.id = f.user_id WHERE lower(u.email) = lower(:email)
UNION ALL SELECT 'brand', b.name FROM favourite_brands f JOIN brands b ON b.id = f.brand_id JOIN users u ON u.id = f.user_id WHERE lower(u.email) = lower(:email)
UNION ALL SELECT 'store', s.name FROM favourite_stores f JOIN stores s ON s.id = f.store_id JOIN users u ON u.id = f.user_id WHERE lower(u.email) = lower(:email);

\echo '--- 5. Latest sales (status 3 = published, 5 = expired; channel 1 online, 2 in store, 3 both)'
SELECT s.title, r.name AS retailer, s.status, s.channel, s.discount_max_pct,
       s.starts_at AT TIME ZONE 'Europe/Berlin' AS starts_berlin, s.ends_at AT TIME ZONE 'Europe/Berlin' AS ends_berlin,
       s.published_at, s.alerts_processed_at
FROM sales s JOIN retailers r ON r.id = s.retailer_id
WHERE NOT s.is_sample ORDER BY s.created_at DESC LIMIT 5;

\echo '--- 5b. Brands and categories of those sales (a followed brand only matches if the sale lists it)'
SELECT s.title, string_agg(DISTINCT b.name, ', ') AS brands, string_agg(DISTINCT c.slug, ', ') AS categories
FROM sales s
LEFT JOIN sale_brands sb ON sb.sale_id = s.id LEFT JOIN brands b ON b.id = sb.brand_id
LEFT JOIN sale_categories sc ON sc.sale_id = s.id LEFT JOIN categories c ON c.id = sc.category_id
WHERE NOT s.is_sample GROUP BY s.id, s.title, s.created_at ORDER BY s.created_at DESC LIMIT 5;

\echo '--- 6. Outbox for this user (kind 1 new sale, 2 ending soon, 3 confirm, 5 opt-in; status 1 pending, 3 sent, 5 skipped)'
SELECT o.kind, o.status, o.scheduled_for, o.sent_at, o.last_error, s.title
FROM notification_outbox o JOIN users u ON u.id = o.user_id LEFT JOIN sales s ON s.id = o.sale_id
WHERE lower(u.email) = lower(:email) ORDER BY o.created_at DESC LIMIT 10;

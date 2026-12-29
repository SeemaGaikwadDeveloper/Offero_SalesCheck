# ⚠ SAMPLE DATA ONLY

Everything in this folder is **fictional development data**. Retailer names,
stores, discounts and dates are invented for testing and are **not real offers**.

Rules (see docs/ARCHITECTURE.md §2):
- Sample rows are seeded only when `ASPNETCORE_ENVIRONMENT=Development`.
- Every sample row carries `is_sample = true` and is shown with a "Sample data" badge.
- The API refuses to start in Production if sample rows exist.

The Berlin sample set lives in
`backend/src/Offero.Infrastructure/Persistence/Seed/berlin-sample.json` (embedded in the
API so the Docker build can include it). In Development it is deleted and re-inserted on
every API start with dates relative to "now". All source URLs use `example.com`.

The sample affiliate feed for the affiliate-feed connector lives in
`backend/src/Offero.Connectors/SampleFeeds/nordlicht-sample.csv` and is published next to the
binaries in `sample-feeds/` (the default `Imports:FeedDirectory`). Product ids start with
`SAMPLE-`, links use `example.com`. In Development the seeder adds the data source
"Nordlicht Mode – Beispiel-Feed (SAMPLE)" that reads it. The feed deliberately contains rows the
connector must ignore (out of stock, no old price, under the minimum discount, an implausible 95 %
discount).

# PostgreSQL 17 + PostGIS 3 built on the official multi-arch postgres image,
# so it runs natively on both Apple Silicon (arm64) and x86_64.
FROM postgres:17-bookworm

RUN apt-get update \
 && apt-get install -y --no-install-recommends \
      postgresql-17-postgis-3 \
      postgresql-17-postgis-3-scripts \
 && rm -rf /var/lib/apt/lists/*

COPY init/ /docker-entrypoint-initdb.d/
# Host files may be owner-only (e.g. 600 on macOS); the postgres user must be able to read them.
RUN chmod -R a+rX /docker-entrypoint-initdb.d

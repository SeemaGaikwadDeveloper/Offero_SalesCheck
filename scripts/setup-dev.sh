#!/usr/bin/env bash
# Creates .env with random development secrets for THIS machine (and, if the .NET SDK is
# installed, the same values as user secrets for `dotnet run`). Nothing secret is ever committed.
#
#   bash scripts/setup-dev.sh            # create .env if missing; (re)store user secrets from it
#   bash scripts/setup-dev.sh --force    # replace an existing .env (new passwords!)
set -euo pipefail
cd "$(dirname "$0")/.."

# Random letters and digits; passwords also get the upper/lower/digit the Identity rules need.
# (pipefail off inside: `head` closing the pipe early is expected, not an error.)
random() { (set +o pipefail; LC_ALL=C tr -dc 'A-Za-z0-9' </dev/urandom | head -c "$1"); }
password() { echo "$(random 20)aZ7"; }
value() { (set +o pipefail; grep -E "^$1=" .env | head -n 1 | cut -d= -f2-) || true; }

if [[ -f .env && "${1:-}" != "--force" ]]; then
  echo ".env already exists – keeping its values (use --force for new secrets)."
  POSTGRES_PASSWORD="$(value POSTGRES_PASSWORD)"
  NOTIFICATIONS_TOKEN_SIGNING_KEY="$(value NOTIFICATIONS_TOKEN_SIGNING_KEY)"
  STAFF_ADMIN_PASSWORD="$(value STAFF_ADMIN_PASSWORD)"
  STAFF_EDITOR_PASSWORD="$(value STAFF_EDITOR_PASSWORD)"
  if [[ -z "$POSTGRES_PASSWORD" || -z "$NOTIFICATIONS_TOKEN_SIGNING_KEY" || -z "$STAFF_ADMIN_PASSWORD" || -z "$STAFF_EDITOR_PASSWORD" ]]; then
    echo "Some secrets in .env are empty (older setup?). Run: bash scripts/setup-dev.sh --force" >&2
    exit 1
  fi
else
  POSTGRES_PASSWORD="$(random 32)"
  NOTIFICATIONS_TOKEN_SIGNING_KEY="$(random 64)"
  STAFF_ADMIN_PASSWORD="$(password)"
  STAFF_EDITOR_PASSWORD="$(password)"

  sed -e "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=${POSTGRES_PASSWORD}|" \
      -e "s|^NOTIFICATIONS_TOKEN_SIGNING_KEY=.*|NOTIFICATIONS_TOKEN_SIGNING_KEY=${NOTIFICATIONS_TOKEN_SIGNING_KEY}|" \
      -e "s|^STAFF_ADMIN_PASSWORD=.*|STAFF_ADMIN_PASSWORD=${STAFF_ADMIN_PASSWORD}|" \
      -e "s|^STAFF_EDITOR_PASSWORD=.*|STAFF_EDITOR_PASSWORD=${STAFF_EDITOR_PASSWORD}|" \
      .env.example > .env
  chmod 600 .env
  echo "Created .env (readable only by you)."
fi

# Same values for running the API and worker with `dotnet run` against the Docker database.
if command -v dotnet >/dev/null 2>&1; then
  PORT="$(grep -E '^POSTGRES_PORT=' .env | cut -d= -f2)"
  CS="Host=localhost;Port=${PORT:-5432};Database=offero;Username=offero;Password=${POSTGRES_PASSWORD}"
  for project in backend/src/Offero.Api backend/src/Offero.Worker; do
    dotnet user-secrets set "ConnectionStrings:Postgres" "$CS" --project "$project" >/dev/null
    dotnet user-secrets set "Notifications:TokenSigningKey" "$NOTIFICATIONS_TOKEN_SIGNING_KEY" --project "$project" >/dev/null
  done
  dotnet user-secrets set "StaffSeed:Users:0:Password" "$STAFF_ADMIN_PASSWORD" --project backend/src/Offero.Api >/dev/null
  dotnet user-secrets set "StaffSeed:Users:1:Password" "$STAFF_EDITOR_PASSWORD" --project backend/src/Offero.Api >/dev/null
  echo "Stored the same values as .NET user secrets (for dotnet run)."
fi

cat <<INFO

Development sign-in (http://localhost:5173/login):
  Admin   admin@offero.local   ${STAFF_ADMIN_PASSWORD}
  Editor  editor@offero.local  ${STAFF_EDITOR_PASSWORD}
They are stored in .env. If a database volume from an older setup exists, run
'docker compose down -v' once so PostgreSQL starts with the new password.
INFO

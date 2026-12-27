#!/usr/bin/env bash
# Check deploy/.env before starting the FastBip production stack.
# Prints PASS / WARN / FAIL lines only. Secret values are never printed.
#
# Usage:
#   ./preflight.sh                     # requires EMAIL_* (password reset ready)
#   ./preflight.sh --allow-no-email    # email optional (forgot-password returns 503)
#   ENV_FILE=/path/to/.env ./preflight.sh
#
# Exit code: 0 = no blocking failure; 1 = at least one FAIL.
set -uo pipefail

cd "$(dirname "$0")"

ENV_FILE="${ENV_FILE:-./.env}"
ALLOW_NO_EMAIL=0
for arg in "$@"; do
  case "$arg" in
    --allow-no-email) ALLOW_NO_EMAIL=1 ;;
    -h|--help) sed -n '2,11p' "$0"; exit 0 ;;
    *) echo "Unknown option: $arg" >&2; exit 2 ;;
  esac
done

FAIL=0
WARN=0
ok()   { echo "PASS: $1"; }
warn() { echo "WARN: $1"; WARN=$((WARN + 1)); }
fail() { echo "FAIL: $1"; FAIL=$((FAIL + 1)); }

[ -f "$ENV_FILE" ] || { echo "FAIL: environment file not found: $ENV_FILE"; exit 1; }

# Read a key from the env file without sourcing it.
get_env() {
  local key="$1" val
  val="$(grep -E "^[[:space:]]*${key}=" "$ENV_FILE" | tail -n 1 | cut -d= -f2- || true)"
  val="${val%$'\r'}"
  if [[ "$val" =~ ^\"(.*)\"$ ]]; then val="${BASH_REMATCH[1]}"; fi
  if [[ "$val" =~ ^\'(.*)\'$ ]]; then val="${BASH_REMATCH[1]}"; fi
  printf '%s' "$val"
}

is_placeholder() {
  local v="$1"
  [ -z "$v" ] && return 0
  case "$v" in
    CHANGE_ME*|change_me*|REPLACE*|TODO*|changeme*|password|secret|yourdomain*|*.example.com|example.com|localhost)
      return 0 ;;
  esac
  return 1
}

# ── File safety ────────────────────────────────────────────────────────────
mode="$(stat -c '%a' "$ENV_FILE" 2>/dev/null || true)"
if [ -n "$mode" ] && [ $((8#$mode & 8#077)) -ne 0 ]; then
  warn "env file permissions are $mode; run: chmod 600 deploy/.env"
else
  ok "env file permissions are restrictive"
fi

if git rev-parse --is-inside-work-tree >/dev/null 2>&1; then
  if git ls-files --error-unmatch -- "$ENV_FILE" >/dev/null 2>&1; then
    fail "env file is tracked by git; remove it from the index and rotate its secrets"
  else
    ok "env file is not tracked by git"
  fi
fi

# ── Public hostname / TLS ──────────────────────────────────────────────────
APP_HOST="$(get_env APP_HOST)"
if [ -z "$APP_HOST" ]; then
  fail "APP_HOST is empty (needed by Caddy for automatic HTTPS)"
elif is_placeholder "$APP_HOST"; then
  fail "APP_HOST is still a placeholder or local name"
elif [[ "$APP_HOST" =~ ^[0-9.]+$ ]]; then
  fail "APP_HOST must be a DNS name, not an IP address"
elif ! [[ "$APP_HOST" =~ ^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+$ ]]; then
  fail "APP_HOST must be a lowercase hostname without scheme, port or path (e.g. fastbip.yourdomain.com)"
else
  ok "APP_HOST is a valid public hostname"
fi

# ── PostgreSQL ─────────────────────────────────────────────────────────────
PG_DB="$(get_env POSTGRES_DB)"
PG_USER="$(get_env POSTGRES_USER)"
PG_PASS="$(get_env POSTGRES_PASSWORD)"
CS="$(get_env CONNECTION_STRING)"

[ -n "$PG_DB" ] && ok "POSTGRES_DB is set" || fail "POSTGRES_DB is empty"
[ -n "$PG_USER" ] && ok "POSTGRES_USER is set" || fail "POSTGRES_USER is empty"

if [ -z "$PG_PASS" ] || is_placeholder "$PG_PASS" || [ "$PG_PASS" = "fastbip" ] || [ "$PG_PASS" = "postgres" ]; then
  fail "POSTGRES_PASSWORD is empty, a placeholder or a default password"
elif [ "${#PG_PASS}" -lt 12 ]; then
  fail "POSTGRES_PASSWORD is shorter than 12 characters"
elif [ "${#PG_PASS}" -lt 16 ]; then
  warn "POSTGRES_PASSWORD is shorter than 16 characters"
else
  ok "POSTGRES_PASSWORD is not a default and has 16+ characters"
fi
case "$PG_PASS" in
  *";"*) fail "POSTGRES_PASSWORD contains ';' which breaks CONNECTION_STRING parsing" ;;
esac

if [ -z "$CS" ]; then
  fail "CONNECTION_STRING is empty"
elif [[ "$CS" == *CHANGE_ME* ]]; then
  fail "CONNECTION_STRING still contains CHANGE_ME"
elif ! [[ "$CS" == *"Host="* && "$CS" == *"Database="* && "$CS" == *"Username="* && "$CS" == *"Password="* ]]; then
  fail "CONNECTION_STRING must contain Host=, Database=, Username= and Password="
else
  if [[ "$CS" =~ Host=([^;]+) ]] && [ "${BASH_REMATCH[1]}" = "postgres" ]; then
    if [ -n "$PG_DB" ] && [[ "$CS" != *"Database=$PG_DB;"* && "$CS" != *"Database=$PG_DB" ]]; then
      fail "CONNECTION_STRING Database does not match POSTGRES_DB"
    elif [ -n "$PG_USER" ] && [[ "$CS" != *"Username=$PG_USER;"* && "$CS" != *"Username=$PG_USER" ]]; then
      fail "CONNECTION_STRING Username does not match POSTGRES_USER"
    elif [ -n "$PG_PASS" ] && [[ "$CS" != *"Password=$PG_PASS;"* && "$CS" != *"Password=$PG_PASS" ]]; then
      fail "CONNECTION_STRING Password does not match POSTGRES_PASSWORD"
    else
      ok "CONNECTION_STRING matches the postgres container settings"
    fi
  else
    ok "CONNECTION_STRING has the required fields (external database host)"
    warn "CONNECTION_STRING uses an external host; make sure SSL mode and firewall rules are set"
  fi
fi

# ── JWT signing key ────────────────────────────────────────────────────────
JWT="$(get_env JWT_SECRET_KEY)"
if [ -z "$JWT" ] || is_placeholder "$JWT"; then
  fail "JWT_SECRET_KEY is empty or a placeholder"
else
  jwt_bytes="$(printf '%s' "$JWT" | wc -c | tr -d ' ')"
  if [ "$jwt_bytes" -lt 32 ]; then
    fail "JWT_SECRET_KEY is shorter than 32 bytes"
  elif [ "$jwt_bytes" -lt 43 ]; then
    warn "JWT_SECRET_KEY is 32-42 characters; 48+ random bytes is stronger"
  else
    ok "JWT_SECRET_KEY has enough entropy length ($jwt_bytes bytes)"
  fi
fi

# ── Web Push (VAPID) ───────────────────────────────────────────────────────
VPUB="$(get_env VAPID_PUBLIC_KEY)"
VPRIV="$(get_env VAPID_PRIVATE_KEY)"
VSUB="$(get_env VAPID_SUBJECT)"
if [ -z "$VPUB" ] || is_placeholder "$VPUB" || ! [[ "$VPUB" =~ ^[A-Za-z0-9_-]{80,100}$ ]]; then
  fail "VAPID_PUBLIC_KEY is empty or not a valid URL-safe base64 public key (generate with: npx web-push generate-vapid-keys)"
else
  ok "VAPID_PUBLIC_KEY has a valid format"
fi
if [ -z "$VPRIV" ] || is_placeholder "$VPRIV" || ! [[ "$VPRIV" =~ ^[A-Za-z0-9_-]{40,60}$ ]]; then
  fail "VAPID_PRIVATE_KEY is empty or not a valid URL-safe base64 private key"
else
  ok "VAPID_PRIVATE_KEY has a valid format"
fi
if [ -n "$VSUB" ]; then
  if [[ "$VSUB" == *localhost* || "$VSUB" == *.local* || "$VSUB" == *example.com* ]]; then
    fail "VAPID_SUBJECT must be a real contact (mailto:admin@yourdomain.com or https://yourdomain.com)"
  elif [[ "$VSUB" =~ ^mailto:[^@[:space:]]+@[^[:space:]]+\.[A-Za-z]{2,}$ || "$VSUB" =~ ^https://[A-Za-z0-9.-]+$ ]]; then
    ok "VAPID_SUBJECT has a valid format"
  else
    fail "VAPID_SUBJECT must start with mailto: or https:// and have a real domain"
  fi
else
  ok "VAPID_SUBJECT is blank (defaults to https://APP_HOST)"
fi

# ── Password reset email (SMTP) ────────────────────────────────────────────
EHOST="$(get_env EMAIL_HOST)"
EPORT="$(get_env EMAIL_PORT)"; EPORT="${EPORT:-587}"
EUSER="$(get_env EMAIL_USERNAME)"
EPASS="$(get_env EMAIL_PASSWORD)"
EFROM="$(get_env EMAIL_FROM_ADDRESS)"
ESEC="$(get_env EMAIL_SECURITY)"; ESEC="${ESEC:-StartTls}"

if [ -z "$EHOST" ] || [ -z "$EFROM" ]; then
  if [ "$ALLOW_NO_EMAIL" -eq 1 ]; then
    warn "EMAIL_* is not configured; forgot-password will answer 503 (allowed by --allow-no-email)"
  else
    fail "EMAIL_HOST and EMAIL_FROM_ADDRESS are empty; forgot-password will answer 503 (pass --allow-no-email to accept this)"
  fi
else
  if is_placeholder "$EHOST" || is_placeholder "$EFROM"; then
    fail "EMAIL_HOST or EMAIL_FROM_ADDRESS is still a placeholder"
  elif ! [[ "$EFROM" =~ ^[^@[:space:]]+@[^@[:space:]]+\.[A-Za-z]{2,}$ ]]; then
    fail "EMAIL_FROM_ADDRESS is not a valid email address"
  elif ! [[ "$EPORT" =~ ^[0-9]+$ ]] || [ "$EPORT" -lt 1 ] || [ "$EPORT" -gt 65535 ]; then
    fail "EMAIL_PORT is not a valid port number"
  elif [ "$EPORT" = "465" ]; then
    fail "EMAIL_PORT=465 (implicit TLS) is not supported; use 587 with EMAIL_SECURITY=StartTls"
  elif [ "$ESEC" != "StartTls" ] && [ "$ESEC" != "None" ]; then
    fail "EMAIL_SECURITY must be StartTls or None"
  else
    if [ -z "$EUSER" ] || [ -z "$EPASS" ] || is_placeholder "$EPASS"; then
      warn "EMAIL_USERNAME or EMAIL_PASSWORD is empty; some SMTP relays need authentication"
    else
      ok "SMTP credentials are present"
    fi
    if [ "$ESEC" = "None" ]; then
      warn "EMAIL_SECURITY=None sends SMTP without TLS; use only for a local test relay"
    else
      ok "SMTP uses STARTTLS on port $EPORT"
    fi
    ok "EMAIL_HOST and EMAIL_FROM_ADDRESS are set"
  fi
fi

echo
if [ "$FAIL" -gt 0 ]; then
  echo "Preflight result: NOT READY ($FAIL failure(s), $WARN warning(s))"
  exit 1
fi
echo "Preflight result: READY ($WARN warning(s))"
exit 0

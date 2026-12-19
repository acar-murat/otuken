#!/usr/bin/env bash
# Writes the backend config the game reads at run time (SPEC 13.1.3) from repository secrets:
#   SUPABASE_URL, SUPABASE_PUBLISHABLE_KEY            (secrets)
#   SUPABASE_CONFIRM_REDIRECT, OTUKEN_STATS_UPLOAD    (optional repository variables)
# Output: Assets/Otuken/Runtime/Online/Resources/Otuken/online-config.json (git-ignored, never committed).
# Without the secrets the build is offline: the file is not written and the game skips the sign-in gate.
# Only a client key is accepted: anything else fails the build instead of shipping it. Never prints values.
set -euo pipefail
OUT="Assets/Otuken/Runtime/Online/Resources/Otuken/online-config.json"

if [[ -z "${SUPABASE_URL:-}" || -z "${SUPABASE_PUBLISHABLE_KEY:-}" ]]; then
  echo "::notice::SUPABASE_URL / SUPABASE_PUBLISHABLE_KEY not set: building without backend (offline mode)."
  rm -f "$OUT"
  exit 0
fi

mkdir -p "$(dirname "$OUT")"
python3 - "$OUT" <<'PY'
import base64, json, os, sys
url = os.environ["SUPABASE_URL"].strip().rstrip("/")
key = os.environ["SUPABASE_PUBLISHABLE_KEY"].strip()

def jwt_role(token):
    parts = token.split(".")
    if len(parts) != 3:
        return None
    try:
        pad = "=" * (-len(parts[1]) % 4)
        return json.loads(base64.urlsafe_b64decode(parts[1] + pad)).get("role")
    except Exception:
        return None

if not url.startswith("https://"):
    print("::error::SUPABASE_URL must be an https URL.")
    sys.exit(1)
if not (key.startswith("sb_publishable_") or jwt_role(key) == "anon"):
    print("::error::SUPABASE_PUBLISHABLE_KEY is not a publishable (client) key. Refusing to put it in a build.")
    sys.exit(1)

config = {
    "url": url,
    "publishable_key": key,
    "confirm_redirect": os.environ.get("SUPABASE_CONFIRM_REDIRECT", "").strip(),
    "stats_upload": os.environ.get("OTUKEN_STATS_UPLOAD", "").strip().lower() == "true",
}
with open(sys.argv[1], "w", encoding="utf-8") as f:
    json.dump(config, f)
PY
echo "Backend config written (values hidden)."

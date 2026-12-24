#!/usr/bin/env bash
# Prints a one-hour HS256 token for local testing only.
set -euo pipefail
: "${JWT_SIGNING_KEY:?set JWT_SIGNING_KEY}"

b64() { openssl base64 -A | tr '+/' '-_' | tr -d '='; }

now=$(date +%s)
header=$(printf '{"alg":"HS256","typ":"JWT"}' | b64)
payload=$(printf '{"sub":"dev-user","iss":"parcels-auth","aud":"parcels-api","nbf":%d,"exp":%d}' \
    "$now" "$((now + 3600))" | b64)
signature=$(printf '%s.%s' "$header" "$payload" | openssl dgst -sha256 -hmac "$JWT_SIGNING_KEY" -binary | b64)

printf '%s.%s.%s\n' "$header" "$payload" "$signature"

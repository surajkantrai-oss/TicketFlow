#!/usr/bin/env bash
set -euo pipefail
[[ $# == 1 && $1 =~ ^https://[a-z0-9.-]+\.azurecontainerapps\.io$ ]] ||
  { echo 'Usage: smoke-test.sh https://<frontend>.azurecontainerapps.io' >&2; exit 1; }
base=$1
curl --proto '=https' --fail --silent --show-error --max-time 60 --retry 4 --retry-all-errors "$base/healthz" >/dev/null
curl --proto '=https' --fail --silent --show-error --max-time 60 --retry 4 --retry-all-errors "$base/" | awk '/<title>TicketFlow<\/title>/ {found=1} END {exit !found}'
curl --proto '=https' --fail --silent --show-error --max-time 60 --retry 4 --retry-all-errors "$base/api/tickets/summary" |
  jq -e '(.total | type == "number") and (.by_status | type == "object") and (.by_priority | type == "object")' >/dev/null
# Verify the anonymous boundary using a body that cannot create a valid ticket.
status=$(curl --proto '=https' --silent --show-error --max-time 30 -o /dev/null -w '%{http_code}' \
  -H 'Content-Type: application/json' --data '{}' "$base/api/tickets")
[[ $status == 401 ]]
printf 'HTTPS UI, liveness, SQL summary and guest write protection passed.\n'

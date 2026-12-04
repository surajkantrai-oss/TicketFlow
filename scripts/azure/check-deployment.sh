#!/usr/bin/env bash
# Read-only deployment configuration and source validation. No Azure commands.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
die() { printf '%s\n' "$1" >&2; exit 1; }

[[ $# == 0 ]] || die 'Usage: check-deployment.sh'
[[ ${AZURE_DEPLOY_ENABLED:-} == true && ${CONFIRM_DEPLOYMENT:-} == true &&
   ${GITHUB_EVENT_NAME:-} == workflow_dispatch && ${GITHUB_REF_TYPE:-} == branch &&
   ${GITHUB_REF_PROTECTED:-} == true && -n ${AZURE_DEFAULT_BRANCH:-} &&
   ${GITHUB_REF:-} == "refs/heads/$AZURE_DEFAULT_BRANCH" ]] ||
  die "Deployment requires explicit enablement, manual confirmation and the protected default branch."
[[ ${GITHUB_SHA:-} =~ ^[0-9a-f]{40}$ && $(git rev-parse HEAD) == "$GITHUB_SHA" &&
   ${GITHUB_RUN_ID:-} =~ ^[0-9]+$ && ${GITHUB_RUN_ATTEMPT:-} =~ ^[0-9]+$ ]] ||
  die "Invalid or mismatched deployment source revision."

for name in AZURE_CLIENT_ID AZURE_TENANT_ID AZURE_SUBSCRIPTION_ID; do
  [[ ${!name:-} =~ ^[[:xdigit:]]{8}-[[:xdigit:]]{4}-[[:xdigit:]]{4}-[[:xdigit:]]{4}-[[:xdigit:]]{12}$ ]] ||
    die "$name must be a configured Azure identifier."
done
[[ ${AZURE_RESOURCE_GROUP:-} =~ ^[a-zA-Z0-9_-]{1,90}$ &&
   ${AZURE_LOCATION:-} =~ ^[a-z0-9]+$ &&
   ${AZURE_NAME_PREFIX:-} =~ ^[a-z][a-z0-9]{2,12}$ &&
   ${AZURE_REGISTRY_NAME:-} =~ ^[a-z0-9]{5,50}$ &&
   ${AZURE_SQL_SERVER_NAME:-} =~ ^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]$ ]] ||
  die "Invalid Azure resource names. See the deployment guide."
for name in AZURE_SQL_ADMIN_PASSWORD AZURE_SQL_RUNTIME_PASSWORD; do
  value=${!name:-}
  [[ $value =~ ^[a-zA-Z0-9\!@_%+=-]{24,96}$ && $value =~ [[:upper:]] &&
     $value =~ [[:lower:]] && $value =~ [0-9] && $value =~ [\!@_%+=-] ]] ||
    die "$name must satisfy the documented password format."
done
unset value
[[ $AZURE_SQL_ADMIN_PASSWORD != "$AZURE_SQL_RUNTIME_PASSWORD" ]] || die 'SQL passwords must differ.'
[[ ${AZURE_JWT_SIGNING_KEY:-} =~ ^[a-zA-Z0-9+/]+={0,2}$ ]] || die 'The JWT signing key must be Base64.'
key_bytes=$(printf '%s' "$AZURE_JWT_SIGNING_KEY" | base64 --decode | wc -c)
[[ $key_bytes -ge 32 ]] || die 'The JWT signing key must contain at least 32 bytes.'
if [[ ${PROVISION_REVIEWER:-false} == true ]]; then
  reviewer_password=${AZURE_REVIEWER_PASSWORD:-}
  [[ -n ${AZURE_REVIEWER_EMAIL:-} && -n ${AZURE_REVIEWER_DISPLAY_NAME:-} &&
     ${#reviewer_password} -ge 14 ]] || die 'The opt-in reviewer settings are incomplete.'
fi
printf 'Deployment settings passed format and source checks.\n'

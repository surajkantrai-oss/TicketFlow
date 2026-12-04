#!/usr/bin/env bash
# Run by the azure-demo job after the separate read-only GitHub preflight.
set -euo pipefail
umask 077
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$root"
die() { printf '%s\n' "$1" >&2; exit 1; }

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
if [[ ${1:-} == check && $# == 1 ]]; then
  printf 'Deployment settings passed format and source checks.\n'
  exit 0
fi
[[ ${1:-} == deploy && $# == 1 ]] || die 'Usage: deploy.sh check|deploy'

subscription=$(az account show --only-show-errors --query id -o tsv)
tenant=$(az account show --only-show-errors --query tenantId -o tsv)
[[ $subscription == "$AZURE_SUBSCRIPTION_ID" && $tenant == "$AZURE_TENANT_ID" ]] ||
  die 'The Azure CLI identity is connected to a different subscription or tenant.'
[[ $(az group exists -n "$AZURE_RESOURCE_GROUP" --only-show-errors) == true ]] ||
  die 'The scoped resource group must be created by the Azure operator before running CD.'

temp=$(mktemp -d)
trap 'rm -rf -- "$temp"' EXIT
export TF_ENVIRONMENT="$AZURE_NAME_PREFIX-env"
export TF_API="$AZURE_NAME_PREFIX-api" TF_WEB="$AZURE_NAME_PREFIX-web"
export TF_MIGRATE="$AZURE_NAME_PREFIX-migrate" TF_REVIEWER="$AZURE_NAME_PREFIX-reviewer"
export TF_SUFFIX="g${GITHUB_SHA:0:10}-r$GITHUB_RUN_ID-a$GITHUB_RUN_ATTEMPT"
export TF_DB=TicketFlow TF_SQL_ADMIN=ticketflow_admin

# Generate secure ARM parameters in a private temporary file. Never emit their values.
parameters="$temp/parameters.json"
write_parameters() {
  jq -n "$1 | { \"\$schema\": \"https://schema.management.azure.com/schemas/2019-04-01/deploymentParameters.json#\", contentVersion: \"1.0.0.0\", parameters: with_entries(.value |= {value: .}) }" > "$parameters"
}
apply() {
  local stage=$1 template=$2
  # ARM/provider error text may contain connection metadata. Keep it out of CI logs.
  if ! az deployment group create --only-show-errors --resource-group "$AZURE_RESOURCE_GROUP" \
    --name "tf-$stage-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT" --mode Incremental \
    --template-file "infra/azure/$template.bicep" --parameters "@$parameters" \
    --query properties.outputs -o json > "$temp/$stage.json" 2> "$temp/azure-error"; then
    die "Azure stage $stage failed. Consult the restricted Azure deployment history."
  fi
}

write_parameters '{location: env.AZURE_LOCATION, environmentName: env.TF_ENVIRONMENT,
  registryName: env.AZURE_REGISTRY_NAME, sqlServerName: env.AZURE_SQL_SERVER_NAME,
  sqlDatabaseName: env.TF_DB, sqlAdmin: env.TF_SQL_ADMIN, sqlAdminPassword: env.AZURE_SQL_ADMIN_PASSWORD,
  pullIdentityName: (env.AZURE_NAME_PREFIX + "-pull"), networkName: (env.AZURE_NAME_PREFIX + "-vnet")}'
apply foundation main
export TF_REGISTRY=$(jq -er '.registryHost.value' "$temp/foundation.json")
export TF_ENV_ID=$(jq -er '.environmentId.value' "$temp/foundation.json")
export TF_ID=$(jq -er '.pullIdentityId.value' "$temp/foundation.json")
sql_host=$(jq -er '.sqlHost.value' "$temp/foundation.json")
[[ $TF_REGISTRY == "$AZURE_REGISTRY_NAME.azurecr.io" &&
   $sql_host == "$AZURE_SQL_SERVER_NAME.database.windows.net" ]] || die 'Unexpected Azure public-cloud hostnames.'
sql_base="Server=tcp:$sql_host,1433;Database=$TF_DB;Encrypt=True;TrustServerCertificate=False;Connect Timeout=15;"
export TF_ADMIN_SQL="${sql_base}User ID=$TF_SQL_ADMIN;Password=$AZURE_SQL_ADMIN_PASSWORD;"
export TF_RUNTIME_SQL="${sql_base}User ID=ticketflow_runtime;Password=$AZURE_SQL_RUNTIME_PASSWORD;"
printf '::add-mask::%s\n' "$TF_ADMIN_SQL" "$TF_RUNTIME_SQL"

export DOCKER_CONFIG="$temp/docker"
mkdir -p "$DOCKER_CONFIG"
az acr login --name "$AZURE_REGISTRY_NAME" --only-show-errors >/dev/null
build_image() {
  local image=$1 directory=$2 digest
  docker buildx build --platform linux/amd64 --push \
    --tag "$TF_REGISTRY/$image:sha-$GITHUB_SHA-$GITHUB_RUN_ID-$GITHUB_RUN_ATTEMPT" \
    --metadata-file "$temp/$image.json" "$directory" >&2 || return 1
  digest=$(jq -er '."containerimage.digest" | select(test("^sha256:[0-9a-f]{64}$"))' "$temp/$image.json")
  printf '%s/%s@%s\n' "$TF_REGISTRY" "$image" "$digest"
}
TF_API_IMAGE=$(build_image ticketflow-api backend/src/TicketTracker.Api)
TF_WEB_IMAGE=$(build_image ticketflow-web frontend)
export TF_API_IMAGE TF_WEB_IMAGE
[[ $TF_API_IMAGE == *@sha256:* && $TF_WEB_IMAGE == *@sha256:* ]] || die 'Image build or push failed.'

export TF_JOB=$TF_MIGRATE TF_OPERATION=--migrate
job_parameters='{
  location: env.AZURE_LOCATION, environmentId: env.TF_ENV_ID, pullIdentityId: env.TF_ID,
  registryHost: env.TF_REGISTRY, image: env.TF_API_IMAGE, jobName: env.TF_JOB, operation: env.TF_OPERATION,
  connectionString: env.TF_ADMIN_SQL
} + (if env.TF_OPERATION == "--migrate" then {runtimePassword: env.AZURE_SQL_RUNTIME_PASSWORD} else
  {reviewerEmail: env.AZURE_REVIEWER_EMAIL, reviewerDisplayName: env.AZURE_REVIEWER_DISPLAY_NAME,
   reviewerPassword: env.AZURE_REVIEWER_PASSWORD} end)'
write_parameters "$job_parameters"
apply migration job
scripts/azure/migrate.sh "$TF_JOB"

if [[ ${PROVISION_REVIEWER:-false} == true ]]; then
  export TF_JOB=$TF_REVIEWER TF_OPERATION=--provision-demo-user
  write_parameters "$job_parameters"
  apply reviewer job
  scripts/azure/migrate.sh "$TF_JOB"
fi

app_parameters='{
  location: env.AZURE_LOCATION, environmentId: env.TF_ENV_ID, pullIdentityId: env.TF_ID,
  registryHost: env.TF_REGISTRY, revisionSuffix: env.TF_SUFFIX
}'
write_parameters "$app_parameters + {appName: env.TF_API, frontend: false, image: env.TF_API_IMAGE,
  connectionString: env.TF_RUNTIME_SQL, jwtSigningKey: env.AZURE_JWT_SIGNING_KEY}"
apply api app
backend=$(jq -er '.fqdn.value' "$temp/api.json")
[[ $backend =~ ^[a-z0-9.-]+\.azurecontainerapps\.io$ ]] || die 'Unexpected backend ingress hostname.'
export TF_API_UPSTREAM="https://$backend"
write_parameters "$app_parameters + {appName: env.TF_WEB, frontend: true, image: env.TF_WEB_IMAGE,
  apiUpstream: env.TF_API_UPSTREAM}"
apply frontend app
hostname=$(jq -er '.fqdn.value' "$temp/frontend.json")
[[ $hostname =~ ^[a-z0-9.-]+\.azurecontainerapps\.io$ ]] || die 'Unexpected frontend ingress hostname.'
scripts/azure/smoke-test.sh "https://$hostname"
printf 'TicketFlow release %s: https://%s\n' "$GITHUB_SHA" "$hostname"
if [[ -n ${GITHUB_STEP_SUMMARY:-} ]]; then
  printf 'TicketFlow release `%s`\n\nhttps://%s\n' "$GITHUB_SHA" "$hostname" >> "$GITHUB_STEP_SUMMARY"
fi

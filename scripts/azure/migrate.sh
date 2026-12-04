#!/usr/bin/env bash
set -euo pipefail
[[ ${AZURE_DEPLOY_ENABLED:-} == true && ${CONFIRM_DEPLOYMENT:-} == true &&
   ${GITHUB_EVENT_NAME:-} == workflow_dispatch && ${GITHUB_REF_PROTECTED:-} == true &&
   -n ${AZURE_DEFAULT_BRANCH:-} && ${GITHUB_REF:-} == "refs/heads/$AZURE_DEFAULT_BRANCH" ]] ||
  { echo 'The protected manual Azure deployment is required.' >&2; exit 1; }
[[ $# == 1 && $1 =~ ^[a-z][a-z0-9]*-(migrate|reviewer)$ &&
   -n ${AZURE_RESOURCE_GROUP:-} && -n ${AZURE_SUBSCRIPTION_ID:-} &&
   $(az account show --only-show-errors --query id -o tsv) == "$AZURE_SUBSCRIPTION_ID" ]] ||
  { echo 'Usage inside the deployment job: migrate.sh <approved-job-name>' >&2; exit 1; }

flags=(--resource-group "$AZURE_RESOURCE_GROUP" --name "$1" --only-show-errors)
execution=$(az containerapp job start "${flags[@]}" --query name -o tsv)
[[ -n $execution ]] || { echo 'No Azure job execution ID returned.' >&2; exit 1; }
for ((attempt=0; attempt<72; attempt++)); do
  status=$(az containerapp job execution show "${flags[@]}" --job-execution-name "$execution" \
    --query properties.status -o tsv 2>/dev/null) || status=Pending
  case "$status" in
    Succeeded) printf '%s succeeded.\n' "$execution"; exit 0 ;;
    Failed|Stopped|Degraded) printf '%s finished with status %s.\n' "$execution" "$status" >&2; exit 1 ;;
  esac
  sleep 10
done
echo 'Timed out waiting for the Azure job. Check its execution before retrying.' >&2
exit 1

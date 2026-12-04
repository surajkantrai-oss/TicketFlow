#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
for tool in bicep actionlint jq ruby; do
  command -v "$tool" >/dev/null || { printf 'Missing %s. See the Azure deployment guide.\n' "$tool" >&2; exit 1; }
done
temp=$(mktemp -d)
param_copy=$(mktemp infra/azure/.validation-XXXXXX)
trap 'rm -rf -- "$temp"; rm -f -- "$param_copy" "$param_copy.bicepparam"' EXIT
mv "$param_copy" "$param_copy.bicepparam"
cp infra/azure/main.bicepparam.example "$param_copy.bicepparam"
for template in infra/azure/*.bicep; do
  bicep lint "$template"
  bicep build --no-restore "$template" --outfile "$temp/$(basename "$template" .bicep).json"
done
AZURE_SQL_ADMIN_PASSWORD='' bicep build-params --no-restore "$param_copy.bicepparam" --outfile "$temp/parameters.json"
jq -e '.parameters.sqlAdminPassword.value == "" and (.parameters.registryName.value | type == "string")' "$temp/parameters.json" >/dev/null
actionlint
for script in scripts/azure/*.sh; do bash -n "$script"; done

ruby -ryaml -e '
deploy = YAML.safe_load(File.read(".github/workflows/azure-deploy.yml"), aliases: true)
abort "Unexpected deployment trigger" unless deploy.fetch("on").keys == ["workflow_dispatch"]
jobs = deploy.fetch("jobs")
abort "Unexpected OIDC permissions" unless deploy.fetch("permissions") == {} &&
  jobs.select { |_, job| job.fetch("permissions", {})["id-token"] == "write" }.keys == ["deploy"]
gate = jobs.fetch("deploy").fetch("if")
%w[workflow_dispatch AZURE_DEPLOY_ENABLED confirm_deployment ref_protected default_branch].each do |part|
  abort "Missing deployment guard #{part}" unless gate.include?(part)
end
abort "Missing environment or preflight" unless jobs.dig("deploy", "environment") == "azure-demo" &&
  jobs.dig("deploy", "needs") == "preflight" && deploy.dig("concurrency", "cancel-in-progress") == false
'

# Guard tests must fail before the script tries to reach Azure.
for guard_case in push disabled unconfirmed wrong-branch; do
  event=workflow_dispatch enabled=true confirmed=true ref=refs/heads/main
  case "$guard_case" in
    push) event=push ;;
    disabled) enabled=false ;;
    unconfirmed) confirmed=false ;;
    wrong-branch) ref=refs/heads/topic ;;
  esac
  if GITHUB_EVENT_NAME="$event" AZURE_DEPLOY_ENABLED="$enabled" CONFIRM_DEPLOYMENT="$confirmed" \
    GITHUB_REF="$ref" GITHUB_REF_PROTECTED=true GITHUB_REF_TYPE=branch AZURE_DEFAULT_BRANCH=main \
    scripts/azure/check-deployment.sh > "$temp/guard" 2>&1; then
    echo "Unsafe Azure deployment guard: $guard_case" >&2
    exit 1
  fi
  grep -F 'Deployment requires explicit enablement' "$temp/guard" >/dev/null
done

api=backend/src/TicketTracker.Api/Dockerfile
web=frontend/Dockerfile
for dockerfile in "$api" "$web"; do
  awk '$1 == "FROM" && $2 !~ /^(restore|build)$/ && $2 !~ /@sha256:[0-9a-f]+$/ { exit 1 }' "$dockerfile"
  if grep -Ei '^[[:space:]]*(ARG|ENV)[[:space:]].*(password|connectionstrings__|jwt__signingkey)' "$dockerfile"; then
    echo "Unexpected build-time secret or image environment variable" >&2
    exit 1
  fi
done
grep -Fx 'USER $APP_UID' "$api" >/dev/null
grep -Fx 'EXPOSE 8080' "$api" >/dev/null
grep -Fx 'EXPOSE 80' "$web" >/dev/null
grep -Fx '!nginx.conf.template' frontend/.dockerignore >/dev/null
grep -F 'proxy_set_header Authorization $http_authorization;' frontend/nginx.conf.template >/dev/null
printf 'Offline Azure checks passed. No Azure subscription calls were made.\n'

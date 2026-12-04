# Azure deployment guide

Phase 5B prepares future deployment configuration. The resources, credentials and GitHub environment described below require separate authorization. There is currently no public application URL.

## Local validation

Install standalone Bicep 0.49.2, actionlint 1.7.12, Ruby and jq. Run `scripts/azure/validate.sh` from the repository. The validation workflow fetches public release tools, then lints and compiles Bicep, compiles the example parameters, validates workflow and shell syntax, checks the manual guard and inspects Dockerfile configuration. It uses no Azure subscription or identity. Docker and local regression commands remain in [CI/CD](CI_CD.md).

## Future operator setup

1. Get approval for region, costs, synthetic data exposure and Azure permissions. Confirm the selected Azure Public Cloud region supports Container Apps Consumption workload profiles, the selected SQL tier, private endpoints and ACR. Use the dedicated resource group created by an authorized operator with [the subscription-scope template](../infra/azure/resource-group.bicep). Have the operator register Microsoft.App, Microsoft.ContainerRegistry, Microsoft.ManagedIdentity, Microsoft.Network and Microsoft.Sql as applicable.
2. Configure the federated identity and scoped Azure roles. Create the `azure-demo` GitHub environment, enable required reviews where the private repo's plan permits, restrict deployment to the protected default branch, and keep repository variable `AZURE_DEPLOY_ENABLED=false`. The baseline CI push workflow targets `main`. If changing the default branch, change CI's push branch accordingly before enabling CD. [Security and OIDC](AZURE_SECURITY.md)
3. Populate these values in the environment. Keep all secrets outside Git. The example parameter file consumes a variable and contains no password.

| Setting | Storage | Meaning |
|---|---|---|
| `AZURE_DEPLOY_ENABLED` | Repository variable | Leave false. Enable only for the authorized deployment window. |
| `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | Environment variables in GitHub | OIDC identity and the approved Azure tenant/subscription IDs. |
| `AZURE_RESOURCE_GROUP`, `AZURE_LOCATION` | Environment variables in GitHub | Existing scoped group and a region code such as `eastus2`. |
| `AZURE_NAME_PREFIX` | Environment variable in GitHub | 3–13 lowercase letters/digits, beginning with a letter. |
| `AZURE_REGISTRY_NAME`, `AZURE_SQL_SERVER_NAME` | Environment variables in GitHub | Globally unique Azure Registry and Azure SQL names. |
| `AZURE_SQL_ADMIN_PASSWORD`, `AZURE_SQL_RUNTIME_PASSWORD` | Environment secrets | Distinct stable random passwords. Use 24–96 characters from [A–Z, a–z, 0–9, !@_%+=-], with each category present. |
| `AZURE_JWT_SIGNING_KEY` | Environment secret | Independent Base64-encoded random key of at least 32 bytes. Generate with `openssl rand -base64 32` in an approved private context. |
| `AZURE_REVIEWER_EMAIL`, `AZURE_REVIEWER_DISPLAY_NAME` | Optional environment variables in GitHub | Synthetic reviewer identity used only with `provision_reviewer`. |
| `AZURE_REVIEWER_PASSWORD` | Optional environment secret | Password satisfying the application's reviewer policy. |

Azure Container Registry, SQL Basic, a private endpoint and private DNS can incur ongoing charges. Confirm the live regional estimate before enabling. [Cost estimate](AZURE_COST_ESTIMATE.md)

## Future authorized release

1. Verify a successful GitHub CI run on the current protected default-branch SHA. Confirm the deployment scope and approved changes. Dispatch **Azure deployment** on that branch with `confirm_deployment` enabled and `provision_reviewer` enabled only if needed.
2. Preflight checks the branch, the exact CI SHA and the confirmation. The deployment job enforces the `azure-demo` environment, rechecks the branch and validates configuration before it exchanges a GitHub token through Azure Login.
3. The workflow validates the Azure subscription and tenant, applies the foundation in incremental mode, builds both linux/amd64 images and publishes unique SHA/run tags to ACR. Container Apps use the associated digests. Validate registry permission propagation if the first job cannot pull its image.
4. The manual migration job applies both migrations and verifies the contained runtime principal. An optional second manual job provisions a reviewer using the same harmless synthetic-data policy as local. The pipeline waits for each required execution and stops on failure. A GitHub-hosted runner never connects directly to SQL. Application startups leave schema unchanged.
5. The workflow applies the backend and then the frontend, wiring the actual internal HTTPS hostname. The smoke test checks frontend HTML, health, SQL-backed JSON summary and HTTP 401 for an anonymous write probe. Use a reviewer to verify sign-in and controlled create/delete of a synthetic ticket if authorized. The run summary publishes the Azure-generated HTTPS URL only after smoke passes.
6. Keep the tested revision and digest references for recovery, then set `AZURE_DEPLOY_ENABLED=false`. Investigate a failed release using restricted Azure deployment/job diagnostics. [Rollback](AZURE_ROLLBACK.md)

The template's default JWT issuer is `TicketFlow.Azure`, audience `TicketFlow.Web`, and expiry 30 minutes. The Bicep parameters also expose app sizing, networking, tags and SQL/registry tiers for reviewed changes. The Azure SQL connection uses the standard server FQDN, database `TicketFlow`, encryption, certificate validation and a dedicated runtime SQL login. Keep synthetic records in the separate cloud database and verify recovery settings before use.

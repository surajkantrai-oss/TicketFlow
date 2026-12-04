# TicketFlow Azure architecture

This is a future Azure Public Cloud architecture for synthetic assessment data. Phase 5B only compiled and tested configuration locally.

```text
Browser ── HTTPS ──► Nginx Container App (external ingress)
                         │ same-origin /api, re-encrypted upstream
                         ▼
                     ASP.NET Core Container App (internal ingress)
                         │ TLS TCP 1433, private DNS
                         ▼
                     Azure SQL Database (public access disabled)
                         ▲
                     Container Apps migration and optional reviewer jobs
```

- **Foundation.** An operator creates the dedicated resource group and scopes the deployment identity to it. `infra/azure/main.bicep` adds the VNet, delegated Container Apps subnet, separate SQL endpoint subnet, linked private DNS zone, Basic Azure SQL Database, ACR, image-pull identity and a workload profiles environment with a Consumption profile. Prefixes default to a /24 VNet, a /26 apps subnet and a /28 private endpoint subnet. Azure DNS resolves the normal SQL server hostname to the endpoint inside the VNet. [Container Apps VNet sizing](https://learn.microsoft.com/en-us/azure/container-apps/vnet-custom) · [Azure SQL Private Link](https://learn.microsoft.com/en-us/azure/azure-sql/database/private-endpoint-overview?view=azuresql)
- **Runtime.** The frontend listens on port 80 inside the container and ACA terminates public TLS. Nginx receives `TICKETFLOW_API_UPSTREAM` at startup, sets the upstream Host and TLS SNI, verifies the certificate against the image trust store and forwards Authorization. The backend listens on 8080 behind internal HTTPS ingress and runs in Production. Both use HTTP startup, readiness and liveness probes against their existing process health endpoints. SQL and the proxy are checked through the externally reachable summary in the smoke test. [Container Apps service discovery](https://learn.microsoft.com/en-us/azure/container-apps/connect-apps)
- **Images.** Registry Basic keeps images private through Azure authentication. Its public registry network endpoint serves an authorized GitHub-hosted pusher and Container Apps image pulls. The registry has no admin account. A user-assigned identity has registry-scoped AcrPull and is referenced by both apps and the jobs. App deployments use digest references. The default images remain multi-architecture locally. The workflow publishes only a linux/amd64 build during a future approved release. [Managed identity image pulls](https://learn.microsoft.com/en-us/azure/container-apps/managed-identity-image-pull)
- **Database.** The migration job shares the app VNet, uses ACR and reaches private SQL. GitHub Actions calls the management plane to start and poll it. The SQL server uses Proxy connection policy for TCP 1433 and has no public firewall exceptions. Keep default Azure DNS or forward the SQL private zone correctly if introducing custom DNS. Keep the app subnet's platform DNS, control-plane and ACR egress when adding network controls. [SQL connectivity and private endpoints](https://learn.microsoft.com/en-us/azure/azure-sql/database/connectivity-settings?view=azuresql)
- **Scaling.** Each app defaults to 0.25 vCPU, 0.5 GiB, zero minimum replicas and two maximum replicas. The first request can wait for both apps to start. A temporarily higher minimum improves demo latency and increases ongoing cost. Container Apps aggregates no persistent application logs by default. Azure platform metrics and job execution status remain available.

The API retains the App UID. The stock Nginx image retains its root master for the port-80 listener and template initialization, with worker processes using the image's Nginx user. Only the frontend has external ingress. The current design assumes Azure Public Cloud host suffixes and an Azure region supporting all selected services and API versions.

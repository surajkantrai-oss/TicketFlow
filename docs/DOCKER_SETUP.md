# Docker setup

## Services and ports

The Compose app overlay adds Nginx and ASP.NET Core to the same Compose network as the existing SQL service. Nginx serves the compiled SPA and forwards `/api/*` unchanged to `api:8080`. Only Nginx is published by the app overlay, on `127.0.0.1:8095` by default. The base `local-sql` profile retains the existing loopback mapping on TCP 1433 and the named SQL volume. The API has no host port.

Install Docker Engine and Docker Compose v2 or newer. Docker Desktop on Apple Silicon can use the existing emulated SQL Server 2022 Developer container for local evaluation. The app images target the Docker host architecture. On a native Linux x86-64 Docker host, SQL Server and the app images run as amd64. Microsoft supports SQL Server containers on x86-64 Linux and excludes emulation from its support policy. Developer Edition is for development and testing. [SQL Server installation guidance](https://learn.microsoft.com/en-us/sql/linux/install-upgrade/setup?view=sql-server-ver16)

## Configuration

Copy `.env.example` to the ignored `.env`. Replace both placeholder passwords for local SQL with the real local password. If SQL already exists, use its existing credentials. The local app connection uses `Server=sqlserver,1433`, the Compose service DNS name. The host development connection still uses loopback. If port 8095 is occupied, set `TICKETFLOW_WEB_PORT` to a free port before starting the app.

For external SQL Server or Azure SQL, leave the `local-sql` profile off and set `TICKETFLOW_CONNECTION_STRING` to a reachable external connection. Use certificate validation, an existing database and a dedicated principal. The migration principal needs schema change permissions. The runtime principal can use narrower data access permissions by supplying the runtime connection after migration. The API receives explicit `ConnectionStrings__TicketTracker` configuration at runtime. Compose reads its own environment for substitution. ASP.NET Core does not read the project's `.env` directly.

The API receives JWT issuer, audience, expiration and signing key at runtime. Generate and export the key before starting the HTTP service. The frontend forwards the Authorization header and serves the same-origin SPA. Reviewer credentials are passed only to the one-off provisioning command. [Authentication setup](AUTHENTICATION.md)

The app Dockerfiles pin multi-architecture base-image digests and use locked dependency installs. Review and rebuild the pins when applying base-image security updates.

Use `config --quiet` to validate a populated Compose configuration. Rendering the full configuration or inspecting container environments can expose the configured connection string. Keep those outputs private.

## Build, migrate and start

Run from the repository root.

```sh
# Local SQL profile only. Reuse an existing SQL container with its current volume.
docker compose --profile local-sql up -d --no-recreate sqlserver

docker compose -f compose.yml -f compose.app.yml --profile app config --quiet
docker compose -f compose.yml -f compose.app.yml --profile app build
docker compose -f compose.yml -f compose.app.yml --profile app run --rm --no-deps api --migrate
docker compose -f compose.yml -f compose.app.yml --profile app up -d --no-build --wait
```

Run migration once per schema change before serving traffic. The command probes SQL with an authenticated query and a 90-second readiness budget. For a fresh database it can probe `master` first to let EF create the target. It applies the checked-in migration history and exits nonzero on failure. Normal API startup does not run migrations. Existing data remains in the named volume across API and frontend replacement.

## Verify and troubleshoot

- `http://127.0.0.1:8095/` serves the UI. `/healthz` returns 204 from Nginx. `/api/tickets/summary` exercises the proxy, API and SQL.
- The API's internal `/health` is a liveness check. The API image uses its own .NET HTTP probe. Nginx Alpine uses its packaged BusyBox `wget`. A newly created SQL container runs an authenticated `sqlcmd SELECT 1` health probe. A reused legacy SQL container retains its original configuration, and the migration command performs its own SQL readiness check.
- Swagger is off in the default Production-mode container. For a loopback-only review, set `TICKETFLOW_ENVIRONMENT=Development`, rerun the app `up` command, and open `/swagger/index.html` or `/openapi/v1.json`. The host development API still offers Swagger on port 5274.
- An API 502 from Nginx usually indicates the API container is unavailable. Check `docker compose -f compose.yml -f compose.app.yml --profile app ps` and the API logs. Check migration output for SQL connectivity or permission failures. Use a free frontend port or stop your own conflicting listener.
- The proxy permits requests up to 1 MiB. It sets a five-second upstream connect timeout and 30-second read and send timeouts. HTML entrypoint responses revalidate while Vite's hashed assets can be cached for a year.

Stop only the application services with:

```sh
docker compose -f compose.yml -f compose.app.yml --profile app stop frontend api
```

This leaves the SQL container and volume available to the host development workflow.

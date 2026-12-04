# TicketFlow

TicketFlow is a support ticket tracker built with React and strict TypeScript, ASP.NET Core .NET 10, EF Core and SQL Server. The app supports searching, filtering, pagination, summary counts and ticket management.

## Quick Start

Install Docker Engine and Docker Compose v2 or Docker Desktop. Copy `.env.example` to the ignored `.env` and replace the SQL password placeholders. Use the same password for the local SQL service and the app connection. If you already use this repository's SQL container, use its existing password. Generate and export a local signing key as shown in the [authentication setup](docs/AUTHENTICATION.md#configure-the-signing-key). Port 8095 is the default UI port and can be changed with `TICKETFLOW_WEB_PORT`.

```sh
docker compose --profile local-sql up -d --no-recreate sqlserver
docker compose -f compose.yml -f compose.app.yml --profile app build
docker compose -f compose.yml -f compose.app.yml --profile app run --rm --no-deps api --migrate
docker compose -f compose.yml -f compose.app.yml --profile app up -d --no-build --wait
```

Open [TicketFlow](http://127.0.0.1:8095). Guest reads work immediately. Create a reviewer account explicitly to enable write access. [Reviewer account setup](docs/AUTHENTICATION.md#create-the-reviewer-account) Check SQL-backed connectivity at [ticket summary](http://127.0.0.1:8095/api/tickets/summary). The default container runs in Production mode. For Swagger on loopback, set `TICKETFLOW_ENVIRONMENT=Development` in `.env`, rerun the last command, and open [Swagger](http://127.0.0.1:8095/swagger/index.html) or [OpenAPI](http://127.0.0.1:8095/openapi/v1.json).

If startup fails, inspect the migration output and run `docker compose -f compose.yml -f compose.app.yml --profile app ps`. For external SQL, skip the first command and configure a reachable `TICKETFLOW_CONNECTION_STRING` with certificate validation. For platform, storage and troubleshooting details, see [Docker setup](docs/DOCKER_SETUP.md).

Stop the app while keeping the database available:

```sh
docker compose -f compose.yml -f compose.app.yml --profile app stop frontend api
```

## Native development

Install the .NET 10 SDK and Node.js 24. Start the local SQL service as above. Export the same server-side JWT settings used for Compose. The launcher reads the ignored `.env` and supplies the host SQL connection.

```sh
dotnet tool restore
dotnet restore backend/TicketTracker.sln --locked-mode
ASPNETCORE_ENVIRONMENT=Development node --env-file=.env scripts/with-local-sql.mjs dotnet ef database update --project backend/src/TicketTracker.Api
node --env-file=.env scripts/with-local-sql.mjs dotnet run --project backend/src/TicketTracker.Api
```

In another terminal, run `npm ci --prefix frontend` and `npm run dev --prefix frontend`. Open [the UI](http://127.0.0.1:5182) or [native Swagger](http://localhost:5274/swagger). For external SQL, provide `ConnectionStrings__TicketTracker` directly through runtime configuration or .NET user secrets.

## Tests

```sh
dotnet build backend/TicketTracker.sln -c Release --no-restore
TICKETFLOW_REQUIRE_SQL_TESTS=1 node --env-file=.env scripts/with-local-sql.mjs dotnet test backend/TicketTracker.sln -c Release --no-build
npm run typecheck --prefix frontend
npm run lint --prefix frontend
npm run build --prefix frontend
npm test --prefix frontend
```

Playwright uses local Chrome by default. For the live suite, run the native API against a disposable migrated database and provision a temporary account. Export its credentials as `TICKETFLOW_E2E_EMAIL` and `TICKETFLOW_E2E_PASSWORD`. Stop the local Vite process and run `TICKETFLOW_LIVE=1 npm test --prefix frontend`. For the Compose alternative, set `TICKETFLOW_BROWSER_URL=http://127.0.0.1:8095` as well. Backend SQL fixtures create and remove their own temporary databases. See [CI/CD](docs/CI_CD.md) for equivalent commands and hosted workflow status.

## Design, scope and assessment answers

One API owns ticket workflows and uses EF Core directly. Public DTOs isolate persistence fields. SQL Server performs pagination and aggregation. TanStack Query handles server state and runtime schemas verify HTTP responses. [.NET 10 and architecture decisions](docs/ARCHITECTURE.md) · [API contract](docs/API_CONTRACT.md) · [Assumptions](docs/ASSUMPTIONS.md)

TicketFlow requires sign-in for ticket writes. Guest reads are intended for synthetic local data. Restrict access to confidential tickets and require TLS before deployment. SQL Server Developer Edition under x64 emulation is a local workaround. Production planning also needs secret management and operational safeguards. Improvements include concurrency tokens, a database readiness endpoint and broader accessibility verification. [Deployment guide](docs/DEPLOYMENT_GUIDE.md) · [Known limitations](docs/KNOWN_LIMITATIONS.md)

[Part 2 C# and SQL reviews](REVIEW.md) · [AI design bonus](BONUS.md)

[Authentication setup](docs/AUTHENTICATION.md) · [Authentication test evidence](docs/AUTHENTICATION_TEST_EVIDENCE.md)

## Azure deployment configuration

Azure infrastructure templates and deployment workflows are included. Azure resources have not been provisioned and TicketFlow has not been deployed to Azure. The deployment workflow is manual and disabled by default. [Azure deployment guide](docs/AZURE_DEPLOYMENT_GUIDE.md) · [Azure architecture](docs/AZURE_ARCHITECTURE.md) · [Cost estimate](docs/AZURE_COST_ESTIMATE.md)

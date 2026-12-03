# TicketFlow

TicketFlow is a private support ticket tracker for the Acquarius Capstorm Senior Full Stack Engineer assessment. The React dashboard and ticket workspace use the ASP.NET Core API and SQL Server.

## Stack and rationale

- .NET 10 LTS, ASP.NET Core Web API, EF Core 10 SQL Server, xUnit
- React 19, strict TypeScript, Vite, Tailwind CSS
- TanStack Query, React Hook Form, Zod, Lucide React, Recharts
- Docker Compose (optional local emulation) and GitHub Actions

.NET 10 is selected because the assessment permits .NET 8 or later and .NET 10 is the current LTS for this December 2026 build, with more remaining support life. Package versions are stable and dependency lock files are committed.

## Repository layout

```text
backend/                 ASP.NET Core solution, API and xUnit tests
frontend/                React/TypeScript Vite application
docs/                    Requirements, design, audit and roadmap
.github/workflows/       CI definition
compose.yml              Opt-in amd64 SQL Server development profile
```

## Prerequisites

- .NET 10 SDK
- Node.js 20+ and npm
- SQL Server/Azure SQL for persistence work (not needed for Phase 0 liveness)
- Docker Desktop only if choosing the optional emulated local SQL profile

The audit machine uses a workspace-local SDK. In this parent workspace:

```bash
```

## Build and run

```bash
dotnet restore backend/TicketTracker.sln --locked-mode
dotnet build backend/TicketTracker.sln --configuration Release --no-restore
npm ci --prefix frontend
npm run build --prefix frontend
```

For the local SQL Server profile, create an ignored `.env` with a strong `MSSQL_SA_PASSWORD`. Use Node 20.6 or newer. The local launcher reads the password through Node's `--env-file` option and supplies the ASP.NET Core connection string in the child process environment.

```bash
docker compose --profile local-sql up -d sqlserver
dotnet tool restore
ASPNETCORE_ENVIRONMENT=Development node --env-file=.env scripts/with-local-sql.mjs dotnet ef database update --project backend/src/TicketTracker.Api
node --env-file=.env scripts/with-local-sql.mjs dotnet run --project backend/src/TicketTracker.Api
```

Then open `http://localhost:5274/health` and `http://localhost:5274/swagger`. Run the frontend with `npm run dev --prefix frontend` and open `http://127.0.0.1:5182`. Vite proxies relative API requests to the loopback backend. Production hosting can proxy the same paths or supply a public API URL through `VITE_API_BASE_URL`.

## SQL Server configuration

For Azure SQL or an approved remote SQL Server, inject `ConnectionStrings__TicketTracker` through the environment or use the API project's .NET user secrets in Development. Use a dedicated TicketFlow database and certificate validation for remote connections. ASP.NET Core does not load `.env` itself.

The Compose service publishes SQL only on `127.0.0.1:1433` and persists data in a named volume. The amd64 image on Apple Silicon is a local development option. Microsoft does not support SQL Server containers running under emulation. [Microsoft SQL Server installation guidance](https://learn.microsoft.com/en-us/sql/linux/install-upgrade/setup?view=sql-server-ver16)

## Tests

```bash
node --env-file=.env scripts/with-local-sql.mjs dotnet test backend/TicketTracker.sln -c Release --no-build
```

The SQL fixture creates and migrates a fresh `TicketFlow_Test_<uuid>` database and removes that database at teardown. For a remote test server, use `TICKETFLOW_TEST_SQL` with credentials allowed to create and drop the fixture's database. Running tests without that setting skips the SQL cases and runs the unit and liveness tests.

Run frontend browser tests with a local Google Chrome installation. Stop the TicketFlow Vite process first so Playwright can start its own server on port 5182.

```bash
npm run typecheck --prefix frontend
npm run lint --prefix frontend
npm test --prefix frontend
TICKETFLOW_LIVE=1 npm test --prefix frontend
```

The default browser suite covers intercepted responses, accessibility interactions and failure recovery. The live suite also needs the running API and SQL Server. It creates uniquely named verification tickets and deletes them in teardown. Browser artifacts are ignored by Git. Run the SQL query evidence test with `--filter FullyQualifiedName~TicketQueryEvidenceTests --logger 'console;verbosity=detailed'` appended to the backend test command.

## Architecture and engineering choices

The modular monolith keeps HTTP actions in the controller and EF Core queries in the ticket service. DTOs define the public contracts. JSON uses snake_case and string enums. Errors use ProblemDetails, async database work propagates cancellation, and summaries use SQL aggregation.

See [Architecture](docs/ARCHITECTURE.md), [Database design](docs/DATABASE_DESIGN.md), [API contract](docs/API_CONTRACT.md), and [traceability](docs/REQUIREMENTS_TRACEABILITY.md).

## Assumptions and limitations

Defaults are `open` and `medium`; timestamps are UTC; PUT replaces editable fields; deletion is permanent; title search is substring matching; pages default to 20 and cap at 100. The complete list is in [Assumptions](docs/ASSUMPTIONS.md).


## Assessment answers


## Improvements with more time

After mandatory behavior: concurrency with `rowversion`, database readiness health checks, accessibility/component tests, authentication, production observability, rate limiting, full-text search if measured need exists, and an approved Azure deployment.

## Privacy and repository policy

The assessment PDF is excluded. Secrets and local environment files are excluded. This is a standalone local Git repository; nothing has been pushed, published or provisioned.

# TicketFlow

TicketFlow is a private support ticket tracker for the Acquarius Capstorm Senior Full Stack Engineer assessment. This repository currently contains **Phase 0 only**: architecture, contracts, environment findings, an ASP.NET Core health/OpenAPI foundation, EF Core SQL Server mapping, a React/TypeScript application shell and automated verification. Ticket CRUD is not yet implemented.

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

## Verify Phase 0

```bash
dotnet restore backend/TicketTracker.sln --locked-mode
dotnet build backend/TicketTracker.sln --configuration Release --no-restore
dotnet test backend/TicketTracker.sln --configuration Release --no-build

cd frontend
npm ci
npm run build
```

Run the API:

```bash
dotnet run --project backend/src/TicketTracker.Api
```

Then open `http://localhost:5274/health` and `http://localhost:5274/swagger`. Run the frontend with `npm run dev --prefix frontend` and open `http://localhost:5174`.

## SQL Server configuration

Copy `.env.example` to an untracked `.env`, replace placeholders locally, and expose `ConnectionStrings__TicketTracker` to the API process. Do not commit the populated file.

Preferred order on Apple Silicon: approved Azure SQL, approved remote x86-64 SQL Server, then local amd64 emulation for development only. To attempt the optional local profile after Docker Desktop is working:

```bash
docker compose --profile local-sql up -d sqlserver
```

Phase 0 did **not** verify SQL Server connectivity because Docker’s daemon socket was inaccessible and no remote/Azure connection was supplied. No alternate database is used.

## Architecture and engineering choices

This is a modular monolith, not a multi-project Clean Architecture demonstration. Controllers remain HTTP-focused; small services will use EF Core directly; DTOs prevent EF entities from becoming public contracts. JSON uses snake_case strings, errors use ProblemDetails, asynchronous database work will propagate cancellation, and summaries will execute as SQL aggregation.

See [Architecture](docs/ARCHITECTURE.md), [Database design](docs/DATABASE_DESIGN.md), [API contract](docs/API_CONTRACT.md), and [traceability](docs/REQUIREMENTS_TRACEABILITY.md).

## Assumptions and limitations

Defaults are `open` and `medium`; timestamps are UTC; PUT replaces editable fields; deletion is permanent; title search is substring matching; pages default to 20 and cap at 100. The complete list is in [Assumptions](docs/ASSUMPTIONS.md).


## Improvements with more time

After mandatory behavior: concurrency with `rowversion`, database readiness health checks, accessibility/component tests, authentication, production observability, rate limiting, full-text search if measured need exists, and an approved Azure deployment.

## Privacy and repository policy

The assessment PDF is excluded. Secrets and local environment files are excluded. This is a standalone local Git repository; nothing has been pushed, published or provisioned.

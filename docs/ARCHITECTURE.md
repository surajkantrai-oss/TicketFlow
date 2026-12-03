# Architecture

## Decision summary

TicketFlow is a lightweight modular monolith: one ASP.NET Core API, one React SPA and one SQL Server database. Folders separate API contracts, domain model, EF Core data access, focused services and middleware without multiplying projects or introducing repository/unit-of-work wrappers over EF Core.

## Why .NET 10 instead of .NET 8

The assessment permits .NET 8 or later. .NET 10 is the current LTS available for this December 2026 build, provides the longest remaining support window, and aligns ASP.NET Core and EF Core at version 10. .NET 8 is also LTS but has less support lifetime remaining. The project pins compatible stable package lines and uses lock files; adopting .NET 10 is therefore deliberate, not an excuse to use preview packages.

## Boundaries

- `TicketTracker.Api`: HTTP composition root, controllers/endpoints, DTOs, domain and EF configuration.
- `TicketTracker.Tests`: integration and focused unit tests.
- `frontend`: React application organized by components, features, pages, services, hooks, types and shared helpers as those areas gain code.
- SQL Server: persistence and server-side aggregations. No alternate database provider is introduced.

The ticket controller handles HTTP binding and delegates SQL work to a scoped service using `TicketTrackerDbContext`. Public contracts are records distinct from EF entities. The summary groups tickets by status and priority in a single SQL statement and rolls up at most nine counts into a stable response. List counts and page rows are separate queries and can reflect concurrent writes.

## Cross-cutting behavior

- Built-in dependency injection and structured `ILogger` logging.
- RFC 7807 ProblemDetails for errors; validation problems retain field-level details.
- Cancellation tokens flow from controller actions into all EF async methods.
- JSON uses snake_case properties and string enums to match the assessment vocabulary.
- Development CORS permits only the configured local frontend origins.
- Secrets are supplied by environment variables or user secrets, never tracked files.
- OpenAPI and Swagger UI are enabled in Development/Testing, not exposed by default in Production.

## Frontend

TanStack Query owns remote ticket and summary state. React state owns navigation, filters and dialog visibility. React Hook Form and Zod validate inputs before API submission. Zod also verifies successful response shapes at runtime. The dialog guards against duplicate in-flight writes before React updates the visual disabled state. Native dialogs provide modal keyboard behavior. The dashboard uses CSS bars and labelled values to present server aggregates. See [frontend implementation](FRONTEND_IMPLEMENTATION.md).

## Authentication and authorization

The auth controller verifies credentials against SQL Server using the framework password hasher. The JWT bearer middleware authenticates requests, checks the active account in SQL and runs before endpoint authorization. Ticket mutations declare authorization explicitly. Ticket reads and process liveness are public for the synthetic assessment. All signed-in users access the same support workspace.

React keeps its session in an in-memory provider. The shared API client supplies a bearer header on protected calls and rejects redirects. Logout, expiry and matching-session 401 responses clear authentication state and close editors. [Authentication setup](AUTHENTICATION.md)

## Deployment shape

The API and SPA can be deployed independently with Azure SQL or a reachable x86-64 SQL Server. The local Compose service pins `linux/amd64` and publishes SQL Server on loopback. Use emulation for local development only. Microsoft supports SQL Server containers on Linux x86-64 hosts and excludes emulation from its support policy. [Microsoft installation guidance](https://learn.microsoft.com/en-us/sql/linux/install-upgrade/setup?view=sql-server-ver16)

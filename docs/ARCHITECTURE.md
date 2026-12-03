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

Controllers will translate HTTP concerns and delegate workflows to small services. Services will query `TicketTrackerDbContext` directly using EF Core; an extra generic repository would duplicate EF and obscure query behavior. Public contracts are records distinct from EF entities.

## Cross-cutting behavior

- Built-in dependency injection and structured `ILogger` logging.
- RFC 7807 ProblemDetails for errors; validation problems retain field-level details.
- Cancellation tokens flow from controller actions into all EF async methods.
- JSON uses snake_case properties and string enums to match the assessment vocabulary.
- Development CORS permits only the configured local frontend origins.
- Secrets are supplied by environment variables or user secrets, never tracked files.
- OpenAPI and Swagger UI are enabled in Development/Testing, not exposed by default in Production.

## Frontend plan

TanStack Query owns server state and invalidation. React Hook Form plus Zod owns form state and validation. Components remain accessible semantic HTML with visible focus, keyboard operation and restrained motion. The light content area, navy sidebar, indigo actions and reserved status colors form the visual system. Recharts is reserved for priority distribution after the real summary endpoint exists.

## Deployment shape

The API and SPA can be deployed independently, with Azure SQL or a reachable x86-64 SQL Server. The local Compose service explicitly requests `linux/amd64` and is development-only because Microsoft SQL Server container support on Apple Silicon is an emulation path, not the recommended production topology.

# TicketFlow

TicketFlow is a support ticket tracker. Guests can view the dashboard, search and filter by title or status, and open ticket details. Signed-in users can also create, edit, change status, and delete tickets. The dashboard reports counts by status and priority.

![TicketFlow dashboard](docs/screenshots/dashboard.png)

[Sign-in screen](docs/screenshots/phase-5a-login-desktop.png) · [Mobile ticket form](docs/screenshots/create-ticket-mobile.png) · [Mobile sign-in](docs/screenshots/phase-5a-login-mobile.png)

## Architecture

The React and strict TypeScript frontend uses Vite, Tailwind CSS, TanStack Query, React Hook Form, and Zod. An ASP.NET Core .NET 10 Web API owns validation, authorization, and ticket operations. EF Core and SQL Server handle filtering, pagination, and summary aggregation. Nginx serves the production frontend and proxies API requests from the same origin. [Architecture and .NET version choice](docs/ARCHITECTURE.md) · [API contract](docs/API_CONTRACT.md) · [Database design](docs/DATABASE_DESIGN.md)

## Docker quick start

Install Docker with Compose v2. Copy `.env.example` to `.env`. Set a strong local SQL password in both SQL placeholders. When reusing a TicketFlow SQL Server container, use its existing password. Generate a JWT signing key for this environment and export it from the same terminal.

```sh
cp .env.example .env
export Jwt__SigningKey="$(openssl rand -base64 32)"
```

Run these commands after editing `.env`. The explicit migration command applies the Tickets and Users migrations. The web API leaves the schema unchanged at startup.

```sh
docker compose --profile local-sql up -d --no-recreate sqlserver
docker compose -f compose.yml -f compose.app.yml --profile app build
docker compose -f compose.yml -f compose.app.yml --profile app run --rm --no-deps api --migrate
docker compose -f compose.yml -f compose.app.yml --profile app up -d --no-build --wait
```

Open [TicketFlow](http://127.0.0.1:8095) or check the [SQL-backed summary](http://127.0.0.1:8095/api/tickets/summary). Set `TICKETFLOW_WEB_PORT` to change the loopback port. For a reachable SQL Server or Azure SQL database, leave the local SQL profile off and configure `TICKETFLOW_CONNECTION_STRING` with TLS certificate validation. SQL Server Developer Edition under x64 emulation is a local Apple Silicon option. [Docker setup and troubleshooting](docs/DOCKER_SETUP.md)

## Reviewer account and Swagger

Guest reads are available on startup. To enable ticket writes, choose an email and strong password and run the one-off reviewer provisioning command. It hashes the password, uses a unique normalized email, and preserves an existing account on repeated runs. The browser keeps the JWT in memory. Refreshing the page signs the user out. [Reviewer provisioning and JWT setup](docs/AUTHENTICATION.md#create-the-reviewer-account)

For Swagger, set `TICKETFLOW_ENVIRONMENT=Development` in `.env` and rerun the Compose `up` command. Open [Swagger UI](http://127.0.0.1:8095/swagger/index.html), call `POST /api/auth/login`, and use **Authorize** with the returned token. [Swagger authentication guide](docs/AUTHENTICATION.md#browser-and-swagger)

## Native development and tests

Use the .NET 10 SDK and Node.js 24. Start SQL as above, load the server-side JWT settings, then run:

```sh
dotnet tool restore
dotnet restore backend/TicketTracker.sln --locked-mode
ASPNETCORE_ENVIRONMENT=Development node --env-file=.env scripts/with-local-sql.mjs dotnet ef database update --project backend/src/TicketTracker.Api
node --env-file=.env scripts/with-local-sql.mjs dotnet run --project backend/src/TicketTracker.Api
```

In another terminal, run `npm ci --prefix frontend` and `npm run dev --prefix frontend`. The native app opens at [port 5182](http://127.0.0.1:5182), and native Swagger runs at [port 5274](http://localhost:5274/swagger).

```sh
dotnet build backend/TicketTracker.sln -c Release --no-restore
TICKETFLOW_REQUIRE_SQL_TESTS=1 node --env-file=.env scripts/with-local-sql.mjs dotnet test backend/TicketTracker.sln -c Release --no-build
npm run typecheck --prefix frontend
npm run lint --prefix frontend
npm run build --prefix frontend
npm test --prefix frontend
```

For the full live Playwright suite, migrate a disposable database, provision a temporary account, and supply `TICKETFLOW_E2E_EMAIL` and `TICKETFLOW_E2E_PASSWORD` through the test environment. Use `TICKETFLOW_LIVE=1` and, for Docker, `TICKETFLOW_BROWSER_URL=http://127.0.0.1:8095`. [CI and test instructions](docs/CI_CD.md) · [Authentication test evidence](docs/AUTHENTICATION_TEST_EVIDENCE.md)

## CI and Azure readiness

GitHub Actions covers backend, SQL Server, frontend, and browser verification. Deployment configuration is included and validated offline. No Azure resources have been provisioned and the application has not been deployed to Azure. Azure CD is manual and requires explicit enablement, confirmation, and passing CI on the selected commit. [Azure deployment guide](docs/AZURE_DEPLOYMENT_GUIDE.md) · [Azure architecture](docs/AZURE_ARCHITECTURE.md) · [Cost estimate](docs/AZURE_COST_ESTIMATE.md)

## Assumptions and follow-ups

Guest reads are intended for synthetic data. A confidential deployment requires read authorization and trusted HTTPS. Ticket updates use last-write-wins. A concurrency token, SQL readiness check, and broader accessibility testing would be useful next steps. [Assumptions](docs/ASSUMPTIONS.md) · [Known limitations](docs/KNOWN_LIMITATIONS.md)

[C# and SQL code reviews](REVIEW.md) · [Optional AI design](BONUS.md)

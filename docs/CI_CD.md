# CI/CD

The workflow runs on pushes to main, pull requests and manual dispatch. GitHub-hosted jobs use Ubuntu 24.04 with read-only repository permissions. Major action releases are pinned to full commit SHAs. The workflow verifies the project and has no deployment or publication step.

- The backend and browser job restores locked NuGet dependencies, builds Release, installs Chromium and Linux dependencies, starts one runner-local SQL Server, and generates a masked throwaway password. The explicit EF command checks readiness and migrates the browser database. xUnit creates its own fresh databases. `TICKETFLOW_REQUIRE_SQL_TESTS=1` fails the suite if SQL test configuration is missing. The live browser suite runs against the host API and Vite proxy, and failed browser results are retained briefly.
- The frontend job installs dependencies using `npm ci` and runs TypeScript, lint and the Vite production build. Node 24 is the CI and image build baseline.

Run local equivalents after starting SQL Server and setting `.env`:

```sh
dotnet restore backend/TicketTracker.sln --locked-mode
dotnet build backend/TicketTracker.sln -c Release --no-restore
TICKETFLOW_REQUIRE_SQL_TESTS=1 node --env-file=.env scripts/with-local-sql.mjs dotnet test backend/TicketTracker.sln -c Release --no-build
npm ci --prefix frontend
npm run typecheck --prefix frontend
npm run lint --prefix frontend
npm run build --prefix frontend
```

With the native API running and its database migrated, run `TICKETFLOW_LIVE=1 npm test --prefix frontend`. This defaults to local Chrome. To test the containers instead, migrate and start them, then run `TICKETFLOW_LIVE=1 TICKETFLOW_BROWSER_URL=http://127.0.0.1:8095 npm test --prefix frontend` against a disposable database. The Playwright configuration uses the supplied URL directly in that case.

CI workflow: **implemented**. The workflow syntax and local equivalents were checked on macOS using the existing SQL Server and local Chrome. GitHub-hosted execution on Linux has not been verified. [Playwright CI documentation](https://playwright.dev/docs/ci)

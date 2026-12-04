# CI/CD

The workflow runs on pushes to main, pull requests and manual dispatch. GitHub-hosted jobs use Ubuntu 24.04 with read-only repository permissions. Major action releases are pinned to full commit SHAs. The workflow verifies the project and has no deployment or publication step.

- The backend and browser job restores locked NuGet dependencies, builds Release, installs Chromium and Linux dependencies, starts one runner-local SQL Server, and generates masked ephemeral SQL and reviewer passwords and a JWT key. The API migration command checks readiness and migrates the browser database. A one-off CLI command provisions the test account before the native API starts. xUnit creates its own fresh databases. `TICKETFLOW_REQUIRE_SQL_TESTS=1` fails the suite if SQL test configuration is missing. The live browser suite runs against the host API and Vite proxy, and browser traces, videos and automatic screenshots are disabled for the credential-entry workflow.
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

With the native API running and its disposable database migrated, provision a temporary reviewer and export `TICKETFLOW_E2E_EMAIL` and `TICKETFLOW_E2E_PASSWORD` before browser testing. Then run `TICKETFLOW_LIVE=1 npm test --prefix frontend`. This defaults to local Chrome. To test the containers instead, migrate and start them, then run `TICKETFLOW_LIVE=1 TICKETFLOW_BROWSER_URL=http://127.0.0.1:8095 npm test --prefix frontend` against a disposable database. The Playwright configuration uses the supplied URL directly in that case.

CI workflow: **implemented**. The workflow syntax and local equivalents were checked on macOS using the existing SQL Server and local Chrome. GitHub-hosted execution on Linux has not been verified. [Playwright CI documentation](https://playwright.dev/docs/ci)

## Azure readiness

The existing CI workflow still verifies backend, SQL, browser and frontend behavior. `azure-validate.yml` provides subscription-free checks for infrastructure changes. `azure-deploy.yml` requires a protected default-branch manual dispatch, an explicit confirmation, positive enablement and passing CI for the exact commit. No push invokes Azure deployment. Only the guarded deployment job can request an OIDC token. The private GitHub environment must be configured by an authorized operator. Hosted CI, validation and deployment have not run. [Azure deployment guide](AZURE_DEPLOYMENT_GUIDE.md)

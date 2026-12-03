# Phase 5A authentication test evidence

Verification took place on the Apple Silicon development host using the existing SQL Server 2022 Developer x64 container. The browser workflows used disposable synthetic databases and reviewer accounts. They did not use the regular TicketFlow database.

## Commands and results

| Check | Command or procedure | Observed result |
|---|---|---|
| Locked backend restore | `dotnet restore backend/TicketTracker.sln --locked-mode` | Passed. |
| Release compilation | `dotnet build backend/TicketTracker.sln -c Release --no-restore` | Passed with 0 warnings and 0 errors. |
| xUnit with required SQL coverage | `TICKETFLOW_REQUIRE_SQL_TESTS=1 node --env-file=.env scripts/with-local-sql.mjs dotnet test backend/TicketTracker.sln -c Release --no-build` | 22 passed, 0 failed, 0 skipped. 14 use SQL Server. |
| Pending EF changes | `dotnet ef migrations has-pending-model-changes --project backend/src/TicketTracker.Api --configuration Release --no-build` with local SQL configuration | No pending changes. |
| Generated migration SQL | `dotnet ef migrations script 20261203115739_InitialTickets 20261203180739_AddUsersForAuthentication --project backend/src/TicketTracker.Api --configuration Release --no-build` with local SQL configuration | Transaction creates Users and its unique index and records the migration. It contains no Tickets statements. |
| Migration upgrade | `dotnet ef database update 20261203115739_InitialTickets --project backend/src/TicketTracker.Api --configuration Release --no-build`, followed by `dotnet TicketTracker.Api.dll --migrate` or the Compose equivalent | Both migration IDs recorded. A ticket inserted under the baseline schema remained readable after adding Users. |
| Provisioning | `dotnet TicketTracker.Api.dll --provision-demo-user` twice natively and via the one-off Docker command | First execution created the isolated account. Second reported existing credentials unchanged. |
| Frontend checks | `npm run typecheck --prefix frontend`, `npm run lint --prefix frontend`, `npm run build --prefix frontend` | All passed. Docker's frontend build also executed `npm ci`. |
| Native browser | `TICKETFLOW_LIVE=1 npm test --prefix frontend` using the native API and Vite proxy | 22 passed in 21.2 seconds, 0 failed, 0 skipped. |
| Images | `docker compose -f compose.yml -f compose.app.yml --profile app build` | API and frontend images built. |
| Container browser | Same Playwright suite with `TICKETFLOW_BROWSER_URL=http://127.0.0.1:8096` and isolated app containers | 22 passed in 18.2 seconds, 0 failed, 0 skipped. |
| Restart persistence | Restarted only the verification API and frontend and queried the same user and seeded ticket | User and ticket survived. Verification database and app containers were removed afterwards. |
| Compose configuration | `docker compose -f compose.yml -f compose.app.yml --profile app config --quiet` | Passed. |
| Local CI equivalent | Locked restore, Release build, explicit migration, provisioning, required SQL tests, native browser and frontend checks. Parsed workflow YAML and checked each shell script with `bash -n`. | Passed on macOS with local Chrome. GitHub-hosted execution remains unverified. |
| Credential scan | Checked `git check-ignore .env`, tracked Git blobs, changes, compiled frontend, Docker image configuration and history, and file contents of both app images. | Passed for configured credential values and expected secret-file exclusions. |
| Local app migration | `docker compose -f compose.yml -f compose.app.yml --profile app run --rm --no-deps api --migrate` | Users added. Count and ordered SQL digest of all three existing Tickets rows matched before and after migration. SQL container and named volume were unchanged. |

An initial OpenAPI check caught an unresolved bearer-scheme reference. Linking it to the OpenAPI document resolved the assertion. An initial Docker verification used a network shared with the existing app and resolved the baseline API alias. A dedicated frontend/API network isolated that test while retaining access to the existing SQL Server. The results above reflect subsequent successful runs.

## Authentication cases

- SQL tests cover valid login, case-insensitive email lookup, malformed data, generic incorrect-password/unknown/inactive responses, safe response contracts, normalized email uniqueness, idempotent provisioning and the configured hash work factor.
- Protected requests cover missing, invalid and expired tokens, wrong algorithm, issuer and audience, deactivated or deleted accounts, and authenticated CRUD. Rate limiting rejects the thirteenth attempt even with varying forwarded headers.
- Live Playwright scenarios sign in through the SQL-backed API, verify the guest policy, and exercise create, search, filter, pagination, edit, status, summary and delete. They also cover logout and refresh clearing the session.
- The browser tests for network failure, local expiration and a protected write rejected by the server use Playwright interception. SQL-backed tests independently exercise real token rejection. Targeted native and Docker HTTP checks both rejected a correctly signed expired verification token with HTTP 401. The mobile login test uses an emulated viewport and keyboard interaction.
- Swagger through both native and Docker development verified the bearer scheme and executed protected current-user and ticket creation requests. The temporary Swagger ticket was deleted. Ticket reads remain anonymous in the specification.
- Desktop and mobile screenshots use empty login forms. Browser traces, videos and automatic failure screenshots were disabled for the credential-entry workflows.

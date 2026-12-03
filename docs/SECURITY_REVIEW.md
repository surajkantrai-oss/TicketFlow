# Security review

TicketFlow requires a valid signed token for ticket mutations and permits guest reads of synthetic data on loopback. A deployment handling confidential data must restrict reads, require TLS and establish appropriate rate limits, logging and incident procedures.

| ID | Severity | Reproduction and root cause | Resolution and evidence | Remaining risk |
|---|---|---|---|---|
| QA-01 | Medium | Return HTTP 200 with a summary missing the count maps. The API client trusted a TypeScript assertion at runtime. | Added Zod validation for ticket, list and summary responses and verified an error with successful retry in Chromium. | A lost or invalid response after a write can leave the client uncertain whether SQL committed it. |
| QA-02 | Medium | Dispatch multiple submits in the same task while the network response is held. Button state updates after the handler starts. | Added a synchronous dialog write guard. The browser sends one POST for three submit events, preserves input after HTTP 500 and enables retry. | The guard is local to one dialog. It offers no cross-tab protection or server idempotency. |
| QA-03 | Low | Compare the original focus outline against white. It measured 2.98:1. | Updated the content and sidebar colors. Final contrast measured 4.47:1 against white, 4.27:1 against the light canvas and 5.73:1 against active navigation. Browser tests confirmed visible focus behavior and focus return. | No manual screen-reader or physical-device audit. |
| QA-04 | Medium, accepted limitation | Submit a full PUT from a stale form after another client changes the ticket. The API has no concurrency token. | Kept the existing contract. Quick status changes still read fresh editable fields before PUT. Tests cover missing and deleted records, and live updates refresh the relevant views. | Simultaneous writes can replace one another. Conditional writes would require a separate contract decision. |

## Checks without a new defect

- **SQL input.** Production search uses EF `Title.Contains(term)` with a parameter. The isolated SQL tests verified literal apostrophe, percent, underscore and bracket text, along with mixed-case and accent-sensitive search. The captured SQL uses bound filter parameters and an escape character. Validation tests used ordinary and synthetic input on the isolated database.
- **HTML.** React renders titles and descriptions as text. A browser test verified markup-like detail content stayed text and generated no nested `strong` element. This check uses inert synthetic markup.
- **Mass assignment.** Create and update DTOs contain editable fields only. Tests supplied unknown properties and server-owned IDs and timestamps. Those values were ignored, and create retained its server-owned open status.
- **Error disclosure.** A test-only EF command interceptor caused an unexpected failure. The API returned generic 500 ProblemDetails and a trace ID without the synthetic diagnostic, stack trace or test database name. Server logs retain diagnostics and mask EF parameter values. The browser hides server-supplied details on 5xx.
- **Network.** Docker inspection found SQL on loopback only. Development Swagger/OpenAPI returned 200 and the intended Vite origin received CORS permission. The old origin received no permission. On a separate loopback Production-mode host, Swagger/OpenAPI returned 404 and development CORS headers were absent.
- **Secrets.** Git ignores local environment files. The configured SQL password was scanned in memory against tracked history, staged patches and built assets. Frontend requests target HTTP API routes and never use the SQL connection. Vite environment values exposed through `VITE_` are public configuration.
- **Dependencies.** `npm audit --prefix frontend --json` reported zero findings. `dotnet list backend/TicketTracker.sln package --vulnerable --include-transitive` reported no direct or transitive advisories for either project from NuGet.org. These checks reflect the queried feeds at audit time. No upgrade was needed.

## Phase 5A authentication review

- SQL integrates framework-created salted hashes and enforces normalized email uniqueness. The login API returns the same invalid-credentials response for incorrect, inactive and unknown accounts.
- HS256 issuer, audience, signing key, lifetime and claims are checked before endpoint authorization. The active account is checked on each authenticated request. Public health and reads remain available.
- Login throttling uses the immediate connection peer and ignores spoofable forwarding headers. Multiple users behind the local proxy share the same limit.
- The browser keeps its token in memory. Logout clears local state. An already issued JWT remains usable until expiry unless the active-account check rejects it. Token signing provides integrity and authenticity.
- Migration, secret checks, browser and Docker verification are recorded in the [authentication test evidence](AUTHENTICATION_TEST_EVIDENCE.md).

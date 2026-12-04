# Requirements Traceability

Status reflects the Phase 5 handoff. The [QA matrix](QA_TEST_MATRIX.md) records application evidence. Part 2 and the bonus are in the repository root. See [Docker setup](DOCKER_SETUP.md) and [CI/CD](CI_CD.md) for packaging and verification.

| ID | Requirement | Page | Class | Phase | Acceptance criteria | Status |
|---|---|---:|---|---:|---|---|
| GEN-01 | Use C#/ASP.NET Core, SQL Server, React/TypeScript | 1-2 | Mandatory | 0-2 | Projects use fixed stack | Implemented and verified |
| GEN-02 | Candidate can explain every submitted line | 1 | Mandatory | All | Focused code and decision docs | Prepared |
| GEN-03 | Record reasonable assumptions | 1 | Mandatory | 0 | Assumptions document and README | Implemented |
| P1-DM-01 | Ticket fields match assessment | 2 | Mandatory | 0-1 | Model and migration contain all fields | Implemented and verified |
| P1-DM-02 | Title required, maximum 120 characters | 2 | Mandatory | 0-1 | API and DB reject invalid title | Implemented and verified |
| P1-DM-03 | Status limited to open/in_progress/closed | 2 | Mandatory | 0-1 | API and DB constraint enforce values | Implemented and verified |
| P1-DM-04 | Priority limited to low/medium/high | 2 | Mandatory | 0-1 | API and DB constraint enforce values | Implemented and verified |
| P1-BE-01 | Create/list/view/update/delete API | 2 | Mandatory | 1 | Five endpoints pass integration tests | Implemented and verified |
| P1-BE-02 | Status filter, title search, pagination | 2 | Mandatory | 1 | List tests cover all query features | Implemented and verified |
| P1-BE-03 | Validation, sensible status codes, ProblemDetails | 2 | Mandatory | 1 | 400/404 contracts verified | Implemented and verified |
| P1-BE-04 | EF Core with SQL Server and migrations | 2 | Mandatory | 0-1 | Provider configured; migration applies | Implemented and verified |
| P1-BE-05 | Async/await and dependency injection | 2 | Mandatory | 0-1 | Async DB calls accept cancellation; services injected | Implemented and verified |
| P1-BE-06 | Summary counts by status and priority in database | 2 | Mandatory | 1 | SQL translation verified; no client materialization | Implemented and verified |
| P1-BE-07 | At least three automated tests | 2 | Mandatory | 1 | Create, validation, filtering tests pass | Implemented and verified |
| P1-BE-08 | Swagger/OpenAPI exploration | 2 | Mandatory | 0-1 | `/swagger` and JSON document respond | Implemented and verified |
| P1-FE-01 | Connected ticket list, status filter, title search | 2 | Mandatory | 2 | UI drives API query and renders results | Implemented and verified |
| P1-FE-02 | Create form with client validation | 3 | Mandatory | 2 | RHF/Zod validation and submit behavior tested | Implemented and verified |
| P1-FE-03 | Change status and delete ticket | 3 | Mandatory | 2 | Mutations refresh cache; delete confirms | Implemented and verified |
| P1-FE-04 | Loading and error states | 3 | Mandatory | 2 | Clear accessible states for all requests | Implemented and verified |
| P1-FE-05 | Summary panel or chart | 3 | Mandatory | 2 | Uses summary endpoint | Implemented and verified |
| P1-FE-06 | Desktop and mobile layouts | 3 | Mandatory | 2 | Responsive checks pass | Implemented and verified |
| P1-FE-07 | Typed API models; no `any` | 3 | Mandatory | 0-2 | Strict typecheck passes with typed contracts | Implemented and verified |
| P1-OPT-01 | Docker or Compose setup | 3 | Optional | 0, 5 | Compose configuration, app packaging and SQL-backed workflow | Implemented and verified locally |
| P1-OPT-02 | Simple JWT authentication for edits | 3 | Optional | 5A | Guests can read. Only active signed-in users can create, edit, change status or delete. | Implemented with SQL, API and browser coverage. |
| P1-OPT-03 | CI pipeline | 3 | Optional | 0, 5 | GitHub Actions file builds and tests with SQL and Chromium | Implemented; local equivalent passed; hosted run pending |
| P1-OPT-04 | Live Azure deployment | 3 | Optional | 5B configuration only | A live Azure URL serves the application | Bicep and manual CD prepared. Live deployment remains deferred. |
| P1-SUB-01 | Meaningful Git history | 3 | Mandatory | 0-3 | Focused non-empty commits | Implemented and verified |
| P1-SUB-02 | README covers setup, choices, assumptions, improvements | 3 | Mandatory | 0 | Sections are present and accurate | Implemented |
| P2-01 | Review both C# and SQL samples comprehensively | 3-5 | Mandatory | 4 | `REVIEW.md` covers both samples | Complete |
| P2-02 | Rank issues by severity and explain impact | 3 | Mandatory | 4 | Each finding has severity and rationale | Complete |
| P2-03 | Rewrite C# sample | 3-5 | Mandatory | 4 | Async DI-based version compiled independently | Complete |
| P2-04 | Rewrite SQL query and recommend indexes | 5 | Mandatory | 4 | Sargable, null-safe query and index rationale | Complete; synthetic correctness verified |
| BONUS-01 | 8-10 line LLM design covering prompt, failures, cost, latency, privacy | 5 | Optional | 4 | Concise design addresses every topic | Complete; 9 lines |
| SUB-01 | Submit repository link and optional live URL | 5 | Mandatory | 4 | Final submission contains valid links | Planned; no push authorized |
| SUB-02 | Be ready to explain solution and decisions | 1,6 | Mandatory | All | Architecture and code explain the implementation | Documented |

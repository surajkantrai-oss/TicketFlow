# QA test matrix

| Area | Checks | Evidence |
|---|---|---|
| Baseline | Clean commit, Docker and SQL connectivity, migration, build, lint, TypeScript, existing browser and backend suites | 9/9 backend and 8/8 browser tests passed before edits |
| Request validation | Missing, null, blank, Unicode and 120/121-unit titles, trim, null/empty/multiline descriptions, valid/default/unknown/numeric enums, malformed JSON, unsupported media type and extra fields | 400/415 ProblemDetails and valid 201/200 responses on the real SQL fixture |
| Search and paging | Empty/whitespace terms, literal punctuation and wildcard characters, case and accents, no matches, combined status and search, first/last/excess pages, invalid and overflow pagination, ties and page correction after delete | Backend SQL fixture, generated SQL and live browser assertions |
| Integrity | Applied migration, unique PK, required title, title length, title/status/priority checks, UTC create, retained creation time, material and unchanged updates | Direct constraint tests on a generated database, plus API tests and metadata inspection |
| Aggregation | Empty and partial categories, grouped count consistency, mutation refresh | Backend SQL tests and live summary browser checks |
| Failure | Controlled 503, HTTP 400 and 404, malformed-success shape, 500 from simulated DB command failure, slow read, query cancellation and retry | Browser interception, real missing-record requests, and isolated EF interception |
| Mutations | Three rapid form submits produce one POST, failed write keeps values, repeated DELETE returns 404, quick status update preserves other fields | Intercepted browser cases plus isolated SQL and the live browser workflow |
| Accessibility | Keyboard drawer and actions, input labels and errors, Escape and focus restoration, long synthetic text, distribution labels and focus contrast | Chrome at 1440/1024/768/390/360 px and calculated contrast pairs |
| Security | DTO ownership, inert markup, masked parameters, generic 500, development and Production-mode routing, dependency feeds, credentials and Git state | [Security review](SECURITY_REVIEW.md) |
| Fresh setup and cleanup | Each SQL fixture migrates a fresh generated database, serves HTTP through its own TestServer host, then drops that database | Seven SQL xUnit cases passed. Post-run metadata showed zero generated databases and zero live verification tickets |

The SQL-command failure is a simulation through an interceptor. The Docker database was not stopped. Browser timeout testing shortened the native timeout in the test browser. Browser interception and live browser results are recorded separately in the implementation report.

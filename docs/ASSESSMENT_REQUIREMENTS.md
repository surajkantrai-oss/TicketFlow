# Assessment Requirements

Source: the supplied six-page Acquarius Capstorm Senior Full Stack Engineer Technical Assessment. The PDF remains outside this repository and is ignored by Git.

## General rules (page 1)

- Work independently; AI assistants are permitted, but every submitted line must be explainable.
- Fixed core stack: C#/ASP.NET Core, SQL Server, and React/TypeScript.
- Prefer a smaller working, well-explained solution to a large incomplete one.
- Record reasonable assumptions in the README.
- The assessment deadline in the source is three days from receipt. The candidate-supplied calendar dates are 5 December 2026 target and 6 December 2026 deadline.

## Part 1 - Support Ticket Tracker (pages 2-3)

Required technology: ASP.NET Core Web API on .NET 8 or later, EF Core, SQL Server, xUnit or NUnit, and React with TypeScript.

Each ticket contains `id`, required `title` (maximum 120 characters), `description`, `status` (`open`, `in_progress`, `closed`), `priority` (`low`, `medium`, `high`), `created_at`, and `updated_at`.

Backend requirements:

1. Create, list, view, update, and delete endpoints.
2. List filtering by status, title search, and pagination.
3. Input validation with sensible status codes and errors, including ProblemDetails for bad input and 404 for missing tickets.
4. EF Core SQL Server, migrations, async/await, and dependency injection.
5. Database-computed counts by status and priority.
6. At least three automated tests (examples: create, validation, filtering).
7. Swagger/OpenAPI.

Frontend requirements:

1. Ticket list with connected status filter and title search.
2. Create form with client validation.
3. Status update and delete actions.
4. Clear loading and error states.
5. Summary panel or chart using the summary endpoint.
6. Desktop and mobile layouts.
7. Typed API models without `any`.

Optional Part 1 items are Docker/Compose, simple authentication, CI, and a live Azure deployment. The submission requires a repository link with meaningful history, a README covering setup, decisions, assumptions and improvements, plus a live URL only if deployed.

## Part 2 - Code review (pages 3-5)

Review the supplied ASP.NET Core/C# and SQL Server samples as pull-request feedback. Identify bugs, security, performance, reliability and maintainability issues; explain impact; rank by severity; show fixes; provide rewritten C#; rewrite the SQL query; and discuss indexes. Deliver later as `REVIEW.md` (Phase 3). Phase 0 only traces and plans it.

## Optional AI bonus (page 5)

In 8-10 lines, propose LLM-based priority and short-summary suggestions for new tickets. Address call location, prompt design, failures, cost, latency and customer-data protection. No implementation is required. Planned for Phase 3.

## Submission and interview (pages 5-6)

Submit repository link, live URL if any, Part 2 review, optional bonus answer, and relevant approach notes. Shortlisted candidates must explain their code and decisions in a technical discussion.

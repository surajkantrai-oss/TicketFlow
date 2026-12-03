# API Contract

Base content type is `application/json`; JSON properties and enum values use snake_case. CancellationToken is accepted by every asynchronous action and passed to EF Core `*Async` operations.

## Endpoints

| Method | Route | Request | Success | Errors |
|---|---|---|---|---|
| POST | `/api/tickets` | `CreateTicketRequest` | 201 + `TicketResponse`, Location header | 400 validation |
| GET | `/api/tickets` | Query parameters | 200 + `PagedResponse<TicketResponse>` | 400 invalid query |
| GET | `/api/tickets/{id}` | UUID path | 200 + `TicketResponse` | 400 malformed UUID; 404 missing |
| PUT | `/api/tickets/{id}` | `UpdateTicketRequest` | 200 + `TicketResponse` | 400 validation; 404 missing |
| DELETE | `/api/tickets/{id}` | UUID path | 204 | 400 malformed UUID; 404 missing |
| GET | `/api/tickets/summary` | None | 200 + `TicketSummaryResponse` | 500 unexpected |
| GET | `/health` | None | 200 health payload | 503 only when deeper readiness is added |

## DTOs

`CreateTicketRequest`: `title` (required, nonblank string of at most 120 characters), optional `description`, optional `priority` (default medium). The API trims the title before storage and creates tickets in open status.

`UpdateTicketRequest`: required `title`, optional `description`, required `status`, required `priority`. IDs and timestamps are never accepted from the client.

`TicketResponse`: `id`, `title`, `description`, `status`, `priority`, `created_at`, `updated_at`.

`PagedResponse<T>`: `items`, `page`, `page_size`, `total_count`, `total_pages`.

`TicketSummaryResponse`: `by_status`, `by_priority`, `total`. Missing enum groups return zero so clients receive a stable shape.

## List query

`GET /api/tickets?status=open&search=printer&page=1&page_size=20`

- `status`: optional exact enum filter.
- `search`: optional trimmed title substring; empty input acts as no search; maximum 120 characters.
- `page`: integer >= 1, default 1.
- `page_size`: integer 1-100, default 20.
- Ordering is fixed at `created_at DESC, id DESC` for deterministic pagination.
- Count and page queries execute asynchronously in SQL Server.

## Errors and validation

All errors use RFC 7807 `application/problem+json` with `type`, `title`, `status`, `detail`, `instance` and a trace identifier extension. Validation responses additionally expose an `errors` dictionary. Unexpected exceptions are logged structurally and return a generic 500 without internal details. Invalid enums, out-of-range pagination and invalid bodies return 400; absent records return 404; successful deletes return 204.

No EF entity is returned from a controller. Mapping explicitly controls the public API and prevents accidental persistence fields from leaking.

## Phase status

The Phase 2 frontend uses all ticket routes above. Development Swagger UI is at `/swagger`, and OpenAPI JSON is at `/openapi/v1.json`. The model schemas use the same snake_case JSON configuration as the API. The health endpoint reports process liveness.

# Database Design

## Ticket table

| Field | SQL Server type | Null | Decision |
|---|---|---|---|
| `Id` | `uniqueidentifier` | No | Application-generated UUID v7 gives globally safe, time-ordered identifiers and avoids identity disclosure. |
| `Title` | `nvarchar(120)` | No | Unicode; required; length enforced in API and database schema. |
| `Description` | `nvarchar(max)` | Yes | Optional free text. A future cap may be added if product requirements define one. |
| `Status` | `varchar(20)` | No | Lowercase strings: `open`, `in_progress`, `closed`; default `open`. |
| `Priority` | `varchar(10)` | No | Lowercase strings: `low`, `medium`, `high`; default `medium`. |
| `CreatedAt` | `datetimeoffset(7)` | No | UTC instant assigned by the application. |
| `UpdatedAt` | `datetimeoffset(7)` | No | UTC instant refreshed on material update. |

String enums make SQL diagnostics and API values readable. Check constraints defend the allowed sets independently of application validation. API serialization uses the same snake_case strings.

## Constraints and indexes

- Primary key on `Id`.
- Check constraints on status and priority.
- Composite index `(Status, CreatedAt, Id)` supports status-filtered deterministic pages ordered by `CreatedAt DESC, Id DESC`.
- Priority index supports grouped summary aggregation; validate its value with actual plans because the domain has low cardinality.
- A normal index does not efficiently support contains search (`LIKE '%term%'`). Phase 1 will use escaped `EF.Functions.Like` for correctness and acceptable assessment-scale behavior, document the limitation, and consider SQL Server Full-Text Search only when measurements justify it.

## Query behavior

- Default page: 1; default size: 20; maximum size: 100.
- Search trims whitespace, is case-insensitive under the database collation, and matches title substrings.
- Status filter accepts exactly the documented enum value.
- Sort is always `CreatedAt DESC, Id DESC`; the unique tie-breaker prevents duplicate or skipped rows between equal timestamps.
- List response contains items, page, page_size, total_count and total_pages.
- Summary uses separate translated `GROUP BY` queries (status and priority), never loading ticket rows.

## Writes

- Create ignores client-supplied IDs/timestamps/status; defaults are server-owned.
- PUT is a complete replacement of editable fields and requires a valid status and priority. Immutable ID/created timestamp remain unchanged; updated timestamp changes only on success.
- Delete is a hard delete returning 204. No audit/retention requirement was supplied; soft delete would add unrequested complexity. This assumption must be revisited if compliance requirements appear.
- Concurrent-write protection is not required by the assessment. A `rowversion` plus conditional updates is the first improvement if multi-agent edits become realistic.

## Migrations and connectivity

The EF model is prepared in Phase 0. The initial migration and database application belong to Phase 1 because no SQL Server endpoint was reachable and Docker was unavailable during the audit. No connectivity success is claimed.

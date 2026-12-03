# Database Design

## Ticket table

| Field | SQL Server type | Null | Decision |
|---|---|---|---|
| `Id` | `uniqueidentifier` | No | Application-generated UUID v7. SQL Server GUID ordering is used only as a unique sort tie-breaker. |
| `Title` | `nvarchar(120)` | No | Unicode; required; length enforced in API and database schema. |
| `Description` | `nvarchar(max)` | Yes | Optional free text. A future cap may be added if product requirements define one. |
| `Status` | `varchar(20)` | No | Lowercase strings: `open`, `in_progress`, `closed`; default `open`. |
| `Priority` | `varchar(10)` | No | Lowercase strings: `low`, `medium`, `high`; default `medium`. |
| `CreatedAt` | `datetimeoffset(7)` | No | UTC instant assigned by the application. |
| `UpdatedAt` | `datetimeoffset(7)` | No | UTC instant refreshed on material update. |

String enums make SQL diagnostics and API values readable. Check constraints defend the allowed sets independently of application validation. API serialization uses the same snake_case strings.

## Constraints and indexes

- Primary key on `Id`.
- Check constraints on status, priority and nonblank title.
- Composite index `(Status, CreatedAt, Id)` supports status-filtered deterministic pages ordered by `CreatedAt DESC, Id DESC`.
- The unfiltered list uses the `(CreatedAt, Id)` ordering index.
- Contains search uses EF Core's parameterized string translation with literal substring semantics. A normal B-tree index cannot seek arbitrary substrings.

## Query behavior

- Default page: 1; default size: 20; maximum size: 100.
- Search trims whitespace and matches literal substrings using the title column's explicit case-insensitive, accent-sensitive collation.
- Status filter accepts exactly the documented enum value.
- Sort is always `CreatedAt DESC, Id DESC`; the unique tie-breaker prevents duplicate or skipped rows between equal timestamps.
- List response contains items, page, page_size, total_count and total_pages.
- Summary issues one SQL `GROUP BY` over status and priority and materializes at most nine grouped counts.

## Writes

- Create ignores client-supplied IDs/timestamps/status; defaults are server-owned.
- PUT is a complete replacement of editable fields and requires a valid status and priority. Immutable ID/created timestamp remain unchanged; updated timestamp changes only on success.
- Delete is a hard delete returning 204. No audit/retention requirement was supplied; soft delete would add unrequested complexity. This assumption must be revisited if compliance requirements appear.
- Concurrent-write protection is not required by the assessment. A `rowversion` plus conditional updates is the first improvement if multi-agent edits become realistic.

## Migrations and connectivity

The initial migration creates the table, constraints and indexes. Apply it explicitly using EF tooling. The API never applies migrations on startup.

## Users table

| Field | SQL Server type | Null | Decision |
|---|---|---|---|
| `Id` | `uniqueidentifier` | No | Application-generated UUID v7 and JWT subject. |
| `Email` | `nvarchar(254)` | No | Trimmed email used in the profile DTO. |
| `NormalizedEmail` | `nvarchar(254)` | No | Invariant uppercase with binary collation and a unique index. |
| `PasswordHash` | `varchar(512)` | No | Framework-managed salted hash. Binary collation supports exact compare-and-update on rehash. |
| `DisplayName` | `nvarchar(100)` | No | Trimmed name shown in the workspace. |
| `IsActive` | `bit` | No | Active accounts may receive and use tokens. |
| `CreatedAt`, `UpdatedAt` | `datetimeoffset(7)` | No | UTC instants. |

`20261203180739_AddUsersForAuthentication` adds the Users schema and its unique index. The accepted Tickets migration remains in the history. Provisioning checks normalized email and handles a concurrent duplicate through the unique constraint. Users share one workspace. [Provisioning](AUTHENTICATION.md#create-the-reviewer-account)

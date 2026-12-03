# Performance evidence

A Release xUnit run on macOS ARM64 Apple Silicon used isolated ASP.NET Core TestServer hosts and the existing SQL Server 2022 Developer container, version 16.0.4325.4. SQL Server ran x64 under emulation. The generated database contained 240 synthetic tickets, with 120 matching the filter. Timings include HTTP response buffering in TestServer and exclude browser rendering and network TCP for HTTP. The SQL connection still used the local container.

| Warm operation | Requests | SQL commands | Min ms | Median ms | p95 ms | Max ms |
|---|---:|---:|---:|---:|---:|---:|
| Filtered page 3, 20 rows | 30 | 60 | 3.14 | 4.78 | 9.21 | 22.91 |
| Summary | 30 | 30 | 1.43 | 2.13 | 4.26 | 8.95 |

Observations are local development measurements from one sequential run. There was no saturation or scale test. Other xUnit classes could run concurrently.

`TicketQueryEvidenceTests` captured the filtered count and page with bound status and title parameters, descending creation time and ID order, and SQL `OFFSET … FETCH NEXT`. Summary ran one SQL `GROUP BY Status, Priority` with `COUNT(*)`. Counts and the page are intentionally separate commands. Contains search is the likely scaling pressure because a leading wildcard cannot seek to the substring in a conventional B-tree. Offset paging also costs more on deeper pages. Indexes remain unchanged.

The browser regression captured cancellation of an obsolete debounced search. List and detail reads use no-tracking EF queries. Dashboard queries share a short TanStack Query freshness window and are invalidated after writes. The browser mutation guard prevents duplicate requests from a single open dialog. See the implementation report for final Vite bundle output.

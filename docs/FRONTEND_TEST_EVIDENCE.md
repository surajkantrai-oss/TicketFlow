# Frontend test evidence

The final run used Playwright with local Google Chrome on Apple Silicon. Vite served the workspace at `127.0.0.1:5182`, and the proxy forwarded ticket requests to the ASP.NET Core host at `127.0.0.1:5274`. SQL Server used the existing loopback-bound container.

| Suite | Executed | Passed | Failed | Skipped | Blocked |
|---|---:|---:|---:|---:|---:|
| Intercepted browser tests | 2 | 2 | 0 | 0 | 0 |
| Live browser workflow | 1 | 1 | 0 | 0 | 0 |
| Live responsive browser checks | 5 | 5 | 0 | 0 | 0 |
| Backend xUnit, including 2 isolated SQL cases | 9 | 9 | 0 | 0 | 0 |

## Browser workflow

- The dashboard matched real summary counts before changes and after deletions. The intercepted suite separately asserted zero-count rendering and recovery from a controlled HTTP 503.
- The browser created a ticket, obtained its live record, searched by a unique title prefix and changed the status filter. The test checked encoded query parameters, page navigation and return to page one after deleting the last record on page two.
- Details loaded the ticket by ID and rendered markup-like text literally. The browser updated status through full PUT, verified the summary changed, then edited priority. The description survived the status update. Active search remained selected after the edit.
- Cancelling deletion restored details. Confirming deletion removed the row and produced a real 404 on a later read. The test removed its remaining seeds in teardown. A post-run query found zero Phase 2 verification tickets.
- The intercepted form test checked blank-title feedback, a disabled submit button during a pending mutation, server field errors, preservation of values, Escape and focus restoration.

## Responsive screenshots

At 1440, 1024, 768, 390 and 360 px, browser assertions checked dashboard and list rendering, navigation, zero horizontal viewport overflow, initial dialog focus and focus restoration after Escape. Playwright captured `overview.png` and `create-dialog.png` for each width beneath `frontend/test-results/live-live-responsive-dashboard-list-and-dialog-at-<width>px/`. The 1440 px overview and 390 px dialog were visually inspected. The other widths passed the same automated checks. Screenshot artifacts are ignored by Git.

The first run identified a port collision with an unrelated workspace. TicketFlow was moved to its own loopback port. Subsequent runs caught an imprecise accessibility locator and inconsistent form autofocus. The locator now uses the combobox role, and the dialog explicitly focuses the designated field after opening. The timed-out run's uniquely tagged test records were removed.

## Test boundaries

Browser coverage is limited to Chrome and emulated viewport widths. A physical-device or manual screen-reader pass was outside this verification. With the normal `npm test` command, the six live cases are skipped unless `TICKETFLOW_LIVE=1` is set.

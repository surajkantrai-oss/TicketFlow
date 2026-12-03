1. Save the new ticket with its normal defaults and record a classification job in the same transaction so model availability cannot block ticket creation.
2. Have a server-side worker process the job by ticket ID and revision, and discard a stale result if the content changed while the call was running.
3. Redact credentials and personal identifiers before sending the minimum necessary text to an approved provider with server-held credentials and appropriate retention controls.
4. Put the classification rubric in trusted instructions and pass the ticket as delimited untrusted data. Give the model no tools and tell it to ignore instructions embedded in the ticket.
5. Request a structured response containing exactly a priority of low, medium or high and a short summary. Validate the enum, length and format on the server.
6. Bound each call and the total job lifetime, propagate worker shutdown cancellation, and retry only transient failures with capped backoff.
7. Cap input and output tokens and per-tenant request rates. Track token spend, timeouts, validation failures and queue age without logging raw ticket content.
8. Save a successful result as a suggestion separate from the assigned priority. Let support staff accept, edit or dismiss it.
9. Use the job key to deduplicate retries and store at most one suggestion per ticket revision. On permanent failure, keep the saved ticket available for manual triage.

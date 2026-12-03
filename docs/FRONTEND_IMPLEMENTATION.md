# Frontend implementation

The dashboard reads global counts from the summary endpoint. Two distribution panels show labelled counts and relative bars for all status and priority categories, including zeroes. The ticket workspace uses SQL-backed title search, status filtering and pagination. The detail dialog reads the selected record by UUID and exposes edit, quick status update and permanent deletion.

## Component responsibilities

- `App` manages workspace navigation, status selection, open dialogs and notifications.
- `Dashboard` renders the summary query and keeps loading, error and successful zero counts distinct.
- `TicketList` owns the search draft, debounced query value and pagination. The visible table becomes cards at 660 px. A separate navigation breakpoint at 880 px switches the sidebar to a modal drawer.
- `TicketDialog` loads a single ticket and orchestrates create, edit, status and delete mutations. `TicketForm` uses React Hook Form for values and submission state, and Zod for input validation.
- `api.ts` models the backend payloads, constructs query parameters, parses ProblemDetails, handles HTTP 204 and combines query cancellation with a ten-second timeout.

## Caching and errors

Query keys include all server-side list parameters. Search commits after 300 ms and resets to page one. A shortened result set clamps an out-of-range page. Successful writes invalidate ticket lists and the summary, and update or remove relevant detail data. A quick status change reads the latest ticket before PUT so the current title, description and priority travel with the new status. A concurrent edit between that read and PUT remains possible because the backend has no conditional update token.

Reads retry once for network and server errors. Failed mutations require explicit retry. Forms preserve input and map server validation keys to the relevant fields. Mutation success follows confirmation from the API.

## Accessibility and layout

Native dialogues provide modality and Escape handling. Dialog closure restores focus to the original control or the page heading if that control disappeared. Forms have labels, field error descriptions and visible focus. Metrics and distributions use actual textual counts. Ticket descriptions render through React text interpolation. Dates display in local time while retaining the API timestamp in the HTML time element. The design uses a local system font stack, navy navigation, indigo actions, and labelled status and priority colors. There are no animations.

## Local configuration

Development and preview serve only on loopback and proxy relative `/api` requests to port 5274. A deployed frontend can use a same-origin reverse proxy or an intentional `VITE_API_BASE_URL` with matching API CORS policy. Vite variables are public browser configuration. The SQL connection stays in the API process.

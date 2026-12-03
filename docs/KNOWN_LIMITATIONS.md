# Known limitations

- TicketFlow is an unauthenticated local assessment application. Any client that reaches the API can modify tickets. Keep it off unrestricted public networks.
- PUT uses last-write-wins behavior. The quick status control reads current details first, with a remaining race between read and write. The client-side guard limits duplicates within one dialog. A write that times out may still commit.
- Count and page use separate SQL requests and may reflect different instants during concurrent changes. Contains search and offset pagination target small assessment datasets.
- The API accepts null, empty and multiline descriptions. The browser sends a blank description as null. There is no independent description limit beyond the HTTP request limit.
- Local SQL Server uses x64 emulation and the Developer edition. Production needs a supported DB environment, restricted credentials, trusted TLS and a deployment security review.
- Browser verification used desktop Chrome at emulated viewport widths with keyboard checks. Manual screen-reader testing and physical mobile device testing remain open.
- The liveness endpoint reports process health. SQL availability is checked separately. This phase did not stop or disrupt the database server.

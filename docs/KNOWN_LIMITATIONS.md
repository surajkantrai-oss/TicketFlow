# Known limitations

- Guests can read synthetic tickets. Confidential workspaces need read authorization and a supported HTTPS deployment.
- JWTs are memory-only in the browser. Refresh signs the user out. The server supports no refresh tokens or token revocation list. Deactivating or deleting an account blocks its authenticated requests.
- Account provisioning is operator-only. MFA, public registration, password recovery and verification are outside this assessment. The loopback reverse proxy shares one backend rate-limit bucket.
- PUT uses last-write-wins behavior. The quick status control reads current details first, with a remaining race between read and write. The client-side guard limits duplicates within one dialog. A write that times out may still commit.
- Count and page use separate SQL requests and may reflect different instants during concurrent changes. Contains search and offset pagination target small assessment datasets.
- The API accepts null, empty and multiline descriptions. The browser sends a blank description as null. There is no independent description limit beyond the HTTP request limit.
- Local SQL Server uses x64 emulation and the Developer edition. Production needs a supported DB environment, restricted credentials, trusted TLS and a deployment security review.
- Browser verification used desktop Chrome at emulated viewport widths with keyboard checks. Manual screen-reader testing and physical mobile device testing remain open.
- The liveness endpoint reports process health. SQL availability is checked separately. This phase did not stop or disrupt the database server.

- Azure templates and CD are validated locally. Azure provider validation, private DNS, managed identity propagation, Azure SQL integration, HTTPS ingress and rollback remain unverified live. The Consumption configuration can cold-start both tiers. No persistent application log sink is provisioned. [Azure architecture](AZURE_ARCHITECTURE.md)

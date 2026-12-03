# Deployment readiness

The local topology is Browser → loopback Nginx → internal ASP.NET Core → SQL Server. Nginx serves the React bundle without Node or development dependencies in the runtime image. An ASP.NET Core 10 runtime serves the API as the image's unprivileged application user. Only the UI is published by the app overlay. API liveness and database readiness are separate checks.

See [Docker setup](DOCKER_SETUP.md) for the environment, image builds, migration, startup, verification, shutdown and platform notes. The container app defaults to Production mode and loopback. [CI/CD](CI_CD.md) describes the verification workflow and the local regression commands.

Ticket mutations require an active signed-in account. Guest reads are for synthetic assessment data. Before public deployment, restrict ticket reads, require trusted TLS, manage secrets using the target platform and establish rate limits, backups, monitoring and incident procedures. [Authentication limitations](KNOWN_LIMITATIONS.md) Give the API only the SQL permissions it needs and run migrations with a controlled one-off identity. Review production CORS only if the SPA and API use separate origins.

A possible managed architecture uses an HTTPS application gateway or private ingress in front of the static site and API, a private Azure SQL connection and a managed identity or approved secret store. Sizing, service tier, network policy and operational ownership require separate decisions. Phase 5 provisions no cloud resources.

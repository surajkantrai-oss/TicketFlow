# Authentication

TicketFlow allows guest reads of synthetic assessment data. One authenticated support workspace can create, update and delete tickets. In a real deployment, confidential ticket reads should also require authorization.

| Operation | Guest | Signed-in active user |
|---|---|---|
| Dashboard, search, detail and summary | Yes | Yes |
| Create, edit, status change and delete | 401 | Yes |
| Current user | 401 | Yes |
| Liveness | Yes | Yes |

## Configure the signing key

Set `Jwt__Issuer=TicketFlow`, `Jwt__Audience=TicketFlow.Web`, and `Jwt__AccessTokenMinutes=30`. Generate an independent 32-byte key for each environment. For a local shell that will start Compose or the native launcher:

```sh
export Jwt__Issuer=TicketFlow Jwt__Audience=TicketFlow.Web Jwt__AccessTokenMinutes=30
export Jwt__SigningKey="$(openssl rand -base64 32)"
```

Keep settings in the untracked local environment or a server-side secret store. Reuse the same key across replicas of one service. Generating a new key invalidates existing tokens. The API validates configuration before serving HTTP. Migration and provisioning do not issue tokens and can run before a signing key is configured. The Compose frontend does not receive JWT settings.

## Create the reviewer account

Apply migrations before provisioning. Choose a password of at least 14 characters with a number, mixed case and a symbol. Use the shell's hidden input or an approved secret store. Do not put the password in shell history.

```bash
export DemoUser__Email=reviewer@example.test DemoUser__DisplayName=Reviewer
read -rs -p 'Reviewer password: ' DemoUser__Password
printf '\n'
export DemoUser__Password
```

For Compose:

```sh
docker compose -f compose.yml -f compose.app.yml --profile app run --rm --no-deps api --migrate
docker compose -f compose.yml -f compose.app.yml --profile app run --rm --no-deps \
  -e DemoUser__Email -e DemoUser__Password -e DemoUser__DisplayName api --provision-demo-user
unset DemoUser__Password
```

For native development, after loading the workspace SDK and building Release:

```sh
export ASPNETCORE_ENVIRONMENT=Development
node --env-file=.env scripts/with-local-sql.mjs dotnet backend/src/TicketTracker.Api/bin/Release/net10.0/TicketTracker.Api.dll --migrate
node --env-file=.env scripts/with-local-sql.mjs dotnet backend/src/TicketTracker.Api/bin/Release/net10.0/TicketTracker.Api.dll --provision-demo-user
unset DemoUser__Password
```

Provisioning is opt-in, idempotent by unique normalized email, and preserves existing credentials. There is no public account creation endpoint. The Users migration adds its table and unique index without changing the original Tickets migration.

## Security choices

Identity's `PasswordHasher<User>` uses its V3 PBKDF2 format, a framework-generated random salt and 210,000 iterations in this application. ASP.NET Core's documented default is 100,000. Successful login can upgrade a lower-work-factor hash with an atomic compare to avoid overwriting a concurrent password change. [Microsoft Identity configuration](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0)

Unknown, inactive and incorrect-password attempts return the same 401. Unknown and inactive accounts use the dummy hash verification path. Login is limited to 12 attempts per minute per connection peer. The proxy path shares one backend peer budget. The app ignores client-supplied forwarding headers for this decision. A production deployment should enforce appropriate edge limits and trusted proxy configuration.

JWTs use HS256 with five seconds of clock skew. Only `sub`, `jti`, `iat`, issuer, audience and validity timestamps are present. The login and current-user DTOs return safe profile fields separately. JWT verification happens before authorization. It checks the signature, algorithm, issuer, audience, lifetime and required claims. Token validation also checks SQL for an active user, so disabling or deleting an account prevents subsequent authenticated writes.

## Browser and Swagger

React keeps the access token in memory and sends it only to the configured API on protected calls. API requests reject redirects. A page refresh returns to guest mode. Logout and session expiry clear the in-memory session and editing UI. Logout does not revoke a previously issued token server-side. A rejected protected request clears only the session that made the request.

Enable Development mode on loopback for Swagger. Call `POST /api/auth/login` with your reviewer credentials. Copy `access_token` into Swagger's **Authorize** dialogue without adding the Bearer prefix. Protected operations now send the bearer header. Reference `GET /api/auth/me` to check the current account. Treat the returned JWT as a secret and avoid screenshots or logs of the token or password.

For public use, require trusted HTTPS, restrict confidential reads, design token lifecycle and signing-key rotation, consider asymmetric signing or a managed identity provider, and add recovery, MFA, monitoring and edge protections as appropriate.

# ADR-004: Local full-stack Compose and one-shot migrations

## Status

Accepted (Sprint 9, ZEISS-029).

## Context

Evaluators need a single startup command without a host SDK or Node installation.
Existing SQL data, the native development helper and isolated tests must continue
to work. Application instances must not race to migrate or recreate seed rows.

## Decision

Use [Compose](../../compose.yaml) with a project-scoped bridge and the existing
SQL Server digest, service name and `sqlserver-data` mount. Publish only
configurable IPv4 loopback ports. Build Angular into static files and serve
them through Nginx. Use the same origin for SPA routes and relative API calls;
never cache API responses or retry writes. No CORS middleware is needed.

1. SQL Server must pass an authenticated SQL query.
2. Run the same non-root ASP.NET application with the single argument
   `migrate`. Resolve the registered ApplicationDbContext, apply pending EF
   migrations and exit without listening. Only the initial migration seeds
   products. A failure exits nonzero and blocks API startup.
3. Start the regular API without migrations. Keep `/health` independent of
   SQL and use `/ready` to check database connectivity, not schema history.
4. Start Nginx after API readiness; check the compiled index separately.

Build with digest-pinned images. The Microsoft SDK image uses 10.0.405
(the 10.0.16 servicing release; no 10.0.116 SDK image), while native builds
and CI use [global.json](../../global.json). Only the ASP.NET 10.0.16
runtime and published application enter the backend runtime stage.

Use a separate Compose password setting for the fixed `sqlserver,1433`
endpoint. Explicit LocalSql still selects loopback and its published port;
otherwise native/test callers can provide the full connection string.
SqlConnectionStringBuilder quotes credentials. Use the Assessment environment
to opt into Swagger/OpenAPI without Development exception pages.

## Consequences

The database volume outlives containers under the same project name.
Use `up`, not a bare restart, to evaluate dependencies after changes.
Startup checks do not provide continuous orchestration. The local Developer
edition, shared sa credentials visible to Docker administrators, certificate
trust and HTTP are not production security choices. A production design
would need separate runtime and migration privileges and trusted TLS.

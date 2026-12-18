# Product Management

A product and inventory management assessment for Carl Zeiss Vision International.
The .NET 10 backend supports product CRUD, inventory adjustments and queries
through nine REST operations backed by SQL Server. The Angular client manages live inventory.

## Run the complete application

Use Docker Engine with a current Compose plugin supporting `up --wait` on
Linux x86-64. Allow memory for the builds and SQL Server (4 GiB container
limit). Starting SQL Server Developer accepts Microsoft's EULA; use only for
development and assessment. No host .NET, Node or Angular CLI is needed.

From the repository root, **only for a new checkout without an existing file**:

```sh
cp .env.example .env
```

Set `MSSQL_SA_PASSWORD` inside the single quotes in `.env` (unique, at
least eight characters, three of uppercase, lowercase, digits and symbols).
Single quotes preserve literal dollar signs. Never source or commit the file.
For an existing database keep the same project name, volume and password.
Stop conflicting native listeners or adjust `FRONTEND_PORT` (4200),
`API_PORT` (5050) and `MSSQL_PORT` (1433). All publish to 127.0.0.1 only.

```sh
docker compose up --build -d --wait
docker compose ps -a
```

Open [inventory](http://localhost:4200/products) or the
[API](http://localhost:5050/api/products). The example selects
`API_ENVIRONMENT=Assessment` for [Swagger UI](http://localhost:5050/swagger/index.html)
and [OpenAPI](http://localhost:5050/openapi/v1.json) without development
diagnostics. Omit that setting for Production with both routes disabled.

SQL must become healthy, then database-migration must exit **0** before
the API starts. The initial migration inserts eight samples only once.
[Readiness](http://localhost:5050/ready) checks SQL connectivity; [liveness](http://localhost:5050/health)
does not. Nginx serves Angular routes and proxies relative `/api` calls.

```sh
docker compose config --quiet
docker compose logs --tail=80 sqlserver database-migration api frontend
docker compose down
```

Check port conflicts, memory, the original password and migration exit status
on failure. If containers are healthy but localhost times out, check published
ports and Docker bridge connectivity. Do not share environment dumps or
resolved configuration. **Safe shutdown:** `down` retains the named volume;
repeat `up` above to resume. **Destructive:** `down -v` deletes the database;
never use it to troubleshoot development data.

For native development run [SQL only](#local-sql-server-zeiss-006),
[build the backend](#build-and-test), [migrate and start the API](#initialize-the-database-and-run-the-api)
and [start Angular](#angular-client).

## What works today

- `GET /health` returns HTTP 200 when the application is healthy. It does not
  probe a database.
- [Product](src/backend/ProductManagement.Domain/Products/Product.cs) validates
  creation, detail edits and stock adjustments in memory. It does not allocate
  IDs or persist changes. [Infrastructure](src/backend/ProductManagement.Infrastructure/Persistence)
  maps products with EF Core, including generated IDs and a shadow rowversion.
- Integration tests exercise all nine routes and verify ID allocation and
  stock changes through two independent API processes sharing SQL Server.

## Angular client

Start the [development API](#rest-api) first. Use Node 24.24.0 (see
[.nvmrc](.nvmrc)) and npm 11.21.3. No global CLI is required.

```sh
cd src/frontend
npm ci
npm start
```

Open [inventory](http://localhost:4200/products). The standalone shell lazy-loads
the [products feature](src/frontend/src/app/products). Refresh only reads data.
Search and inclusive stock bounds apply after 300 ms. Blank bounds default
to zero and 2147483647. All inventory summarizes the full list, not the
visible matches. Low stock means 1–5 units in the UI only; zero is separate.
Filtered refreshes fetch both lists; concurrent changes can occur between reads.

New Product accepts initial stock. Select a name for UTC details or open
Actions to edit, permanently delete with confirmation, or adjust stock.
Dialogs fetch the current record before acting. After an edit conflict,
reload, compare the latest values with the retained draft and acknowledge
review before saving. Only dedicated stock commands change balances.
Projections are advisory. If a response is lost, reload and reconcile the
balance before submitting another adjustment; a read cannot prove which
writer applied a change. Use mocked HTTP or isolated databases for write tests.
The [CLI proxy](src/frontend/proxy.conf.json) forwards relative `/api/**` requests
to `http://127.0.0.1:5050`. Production hosting must route those requests to
the API and serve the SPA on client routes.

The feature-scoped ProductsStore exposes signals for rows, selection by ID,
pending reads/writes and errors. RxJS switchMap cancels superseded reads.
An empty name clears search. Stock alone uses stock-level; with both filters,
apply inclusive bounds locally to the complete server name results, preserving
SQL matching. Revisit this if results become paginated. One write runs at a
time; success reloads the current query. Never retry an uncertain stock write
automatically. Read back and reconcile first.

ProductApiService reads product JSON as text with lossless-json because
JavaScript numbers cannot represent all decimal(18,2) cents. Keep EUR values
as decimal strings from input through display. Send unquoted numeric tokens,
rejecting out-of-range values and nonzero sub-cent digits. Use plain decimal
notation, not exponents, grouping or locale separators. Precision already
lost upstream cannot be recovered; no client monetary arithmetic is provided.

From the same directory, validate with:

```sh
npm run build
npm run lint
npm run format:check
npm test -- --watch=false
```

## Chromium end-to-end tests

Use the [backend test prerequisites](#build-and-test), Node and npm versions
above, Chromium system libraries and a free loopback port 14200. No Compose,
development credentials or running application are needed. From the repository root:

```sh
cd src/frontend
npm ci
npx playwright install chromium --only-shell
npm run test:e2e
npm run test:e2e -- --repeat-each=2
```

The [runner](tests/Browser/Runner.cs) reuses the integration SQL Server
fixture, applies EF migrations (including eight seeds) to a unique database
and marks product 100000 with the database name. Kestrel starts in an empty
directory with a cleared environment and only the disposable connection,
not LocalSql. Both SQL and Kestrel use ephemeral loopback ports. Playwright
starts Angular on 127.0.0.1:14200 with a temporary proxy, never reusing
a running server. A direct API probe, proxied GET and rendered marker must
agree before writes. One worker runs the journeys; the edit test deletes
its record and the stock race restores the seed balance. The entire database
is discarded after each invocation, even on test failure.

Keep Testcontainers Ryuk enabled. Unlike the application and SQL listeners,
the cleanup helper follows Docker's default port publishing policy, which
can bind all interfaces. Use a trusted local Docker host. The runner limits
execution to eight minutes after build. No credentials go into the proxy.

[Sprint 8 validation](docs/project-status.md#sprint-8-validation): 107 backend,
34 frontend and four Chromium tests passed, including a double browser run.
Mobile and keyboard checks are targeted, not a WCAG audit. Ambiguous stock
transport failures use mocked HTTP, not network fault injection.

## REST API

After [configuring SQL Server](#local-sql-server-zeiss-006) and
[initializing the database](#initialize-the-database-and-run-the-api), start
the Development host from the repository root:

```sh
ASPNETCORE_ENVIRONMENT=Development python3 scripts/local-db.py run --project src/backend/ProductManagement.Api --no-build --no-launch-profile -- --urls http://localhost:5050
```

Base URL: <http://localhost:5050>. In Development or Assessment, open
[Swagger UI](http://localhost:5050/swagger/index.html) or the
[OpenAPI document](http://localhost:5050/openapi/v1.json). ASP.NET Core
generates one document; Swagger UI serves its interactive viewer. Neither
route is mapped in Production. The command above explicitly selects port
5050 instead of the IDE launch profile's default port.

| Method | Path | Success |
| --- | --- | --- |
| GET | `/api/products` | 200 array, ordered by ID |
| POST | `/api/products` | 201 product and Location |
| GET | `/api/products/{id}` | 200 product |
| PUT | `/api/products/{id}` | 204, including current no-ops |
| DELETE | `/api/products/{id}` | 204, hard delete without a version |
| POST | `/api/products/{id}/add-to-stock/{quantity}` | 200 updated product |
| POST | `/api/products/{id}/decrement-stock/{quantity}` | 200 updated product |
| GET | `/api/products/search?name=ens` | 200 literal case-insensitive matches |
| GET | `/api/products/stock-level?min=0&max=10` | 200 inclusive matches |

```sh
curl -i http://localhost:5050/api/products/100000
curl 'http://localhost:5050/api/products/stock-level?min=0&max=10'
```

See [runnable requests](src/backend/ProductManagement.Api/ProductManagement.Api.http)
for all nine operations. Use a disposable assessment database for writes:
Swagger's **Execute** and the HTTP file make real requests. In VS Code REST
Client run the named create and current requests before the edit. The file
uses the created ID, not a seed ID.

POST accepts JSON `name`, optional `description`, `price` and `stock`.
PUT takes the ID from the route and accepts `name`, optional `description`,
`price` and `version`. Omitting description clears it. Unknown JSON properties
are rejected (400), including IDs, timestamps, stock on PUT and version on
POST. Required numeric values must be JSON numbers, not strings or null.
Zero price and initial stock are valid. Both range parameters are required.
Search requires `name`; an explicitly blank value returns `[]`.

Copy the latest opaque `version` from GET into PUT. On a stale version
(even an equivalent edit), reload and reconcile before resubmitting. A
successful PUT has no body: GET again for the current version. Stock
changes also refresh the version. Never blindly replay a stock delta
after an ambiguous transport failure.

### Error responses

Product validation and business failures use `application/problem+json`
with `status`, `title`, `code` and `traceId`. Validation also returns
`errors`, keyed by public field name or `body` for an invalid payload.
Use `traceId` to correlate unexpected errors with server logs.

| Status | Code |
| --- | --- |
| 400 | `validation_failed` |
| 404 | `product_not_found` |
| 409 | `insufficient_stock`, `stock_overflow`, `concurrency_conflict` |
| 500 | `identifier_capacity_exhausted`, `internal_error` |

Unsupported content types can produce framework HTTP 415. A cancelled
client connection may close without a response. Unexpected internal
cancellation on a live request returns 500 `internal_error`.

## Product use cases

The API composes scoped [commands](src/backend/ProductManagement.Application/Products/ProductCommands.cs)
and [queries](src/backend/ProductManagement.Application/Products/ProductQueries.cs)
with the SQL implementation of [IProductRepository](src/backend/ProductManagement.Application/Products/IProductRepository.cs)
and the system UTC clock. All operations take a cancellation token.

- Create accepts name, optional description, EUR price and initial stock.
  SQL Server assigns the ID. Get by six-digit ID, creation, edits and stock
  changes return a [ProductDto](src/backend/ProductManagement.Application/Products/ProductContracts.cs)
  with ID, normalized name and description, price, stock, creation time,
  nullable update time (both UTC) and version.
- Version is the canonical, padded Base64 encoding of the eight rowversion
  bytes. Treat it as opaque. Supply it unchanged as ExpectedVersion with ID,
  name, description and price for an edit. A current normalized no-op keeps
  time and version; stale edits conflict even if equivalent. Delete by ID
  hard-deletes the current row without checking version and returns its ID.
  Deletion never resets the sequence.
- AddStock and DecrementStock accept ID and a positive quantity. See
  [ADR-003](docs/adr/003-stock-concurrency.md) for conditional writes,
  failure classification and transactional read-back.
- GetAll, Search and Filter return ID-ordered snapshots including zero stock.
  Search trims text; blank yields no matches, null or over 150 trimmed
  characters is invalid. Substrings are literal (including %, _ and [) and
  use Latin1_General_100_CI_AS_SC (case-insensitive, accent-sensitive).
  Stock ranges include both bounds and require 0 ≤ minimum ≤ maximum.
- [ProductResult](src/backend/ProductManagement.Application/Products/ProductResult.cs)
  distinguishes success, field validation errors, missing products, insufficient
  stock, overflow, concurrency conflicts and identifier exhaustion. GetAll
  returns the list directly. Unexpected failures and cancellation propagate.
  The controller maps stock to InitialStock and version to ExpectedVersion.

## Build and test

Use the .NET 10 SDK selected by [global.json](global.json) (10.0.116 or a
compatible later patch in the same feature band). Initial restore needs access
to NuGet. Use local Docker Engine on Linux x86-64 for the full integration
suite. It pulls a pinned SQL Server Developer image (Microsoft EULA applies)
and Testcontainers Ryuk. No Node.js, global EF tool or Compose database is
needed for the tests.

From the repository root:

```sh
dotnet tool restore
dotnet restore ProductManagement.slnx
dotnet build ProductManagement.slnx --no-restore
dotnet test tests/ProductManagement.Domain.UnitTests --no-build --no-restore
dotnet test tests/ProductManagement.Application.UnitTests --no-build --no-restore
dotnet test tests/ProductManagement.IntegrationTests --no-build --no-restore
dotnet format ProductManagement.slnx --verify-no-changes --no-restore
```

### What the tests verify

- Domain unit tests check product invariants, boundary values and unchanged
  state after rejection, without HTTP or persistence.
- Application unit tests use a controlled repository and clock to check
  orchestration, validation, cancellation and failure propagation.
- SQL Server integration tests exercise EF migrations, constraints, sequence
  exhaustion, rollback and competing writes through independent contexts.
- Single-host HTTP tests use WebApplicationFactory to check routing, binding,
  serialization, persistence, error handling, health and OpenAPI contracts.
- [Distributed HTTP tests](tests/ProductManagement.IntegrationTests/Products/DistributedHttpTests.cs)
  exercise the built API over TCP, not two clients of one test host.

The SQL fixture uses a disposable Testcontainers server with a fresh database
per case. Keep Ryuk enabled. No manual API startup is needed. To repeat only
the cross-process cases and see PIDs, addresses and database names:

```sh
dotnet test tests/ProductManagement.IntegrationTests --no-build --no-restore --filter FullyQualifiedName~DistributedHttpTests --logger 'console;verbosity=detailed'
```

Each two-host case migrates a fresh database once, marks one seed with its
database name, then starts two Production Kestrel processes on OS-assigned
IPv4 loopback ports. Each process has its own service provider and request
contexts. The launcher uses an empty content root, clears inherited settings
(including LocalSql) and sets the fixture connection string in the child
environment. Each host has 45 seconds to bind, pass the health check and
read the marker. Neither host receives HTTP writes until both are ready.
A separate test checks that an unmarked database causes startup to fail
and that disposal terminates the rejected process. Cleanup has its own
10-second timeout per process, independent of test cancellation. Both
hosts are disposed before the SQL fixture.

Each batch releases up to 20 requests together, split evenly across hosts.
The creation case checks 100 distinct six-digit IDs and Locations, reads
each product through the other host and compares the full ID/name set with
SQL. Stock cases compare accepted balances, refreshed versions and rejection
codes with final persisted stock. A separate edit case checks that a stock
change invalidates a version read through the other host.

These results assume one shared database. Separate database copies do not
coordinate. Neither ID order nor request completion order implies commit
order. A lost response can conceal a committed write: the API does not
guarantee exactly-once delivery or make a blind stock retry safe.

Docker must be reachable and its published ports must accept connections.
Without Docker, run both unit suites and select only the health smoke test:

```sh
dotnet test tests/ProductManagement.IntegrationTests --no-build --no-restore --filter FullyQualifiedName~HealthEndpointTests
```

## Local SQL Server (ZEISS-006)

[Compose](compose.yaml) runs SQL Server 2025 Developer Edition for development
and testing only. Starting it accepts Microsoft's EULA. Use Docker Engine
with Docker Compose on Linux x86-64. The image is pinned by digest to CU11
GDR on Ubuntu 24.04. SQL Server gets 3 GiB within a 4 GiB container limit
to leave room for other memory use.

The verified digest in [compose.yaml](compose.yaml) pulled successfully.
SQL Server 2025 Enterprise Developer Edition reported RTM-CU11-GDR
(17.0.5075.4) on Linux x64, Ubuntu 24.04.5 LTS. Compose created the network
and persistent volume, published only 127.0.0.1:1433 and reported the
container healthy. The SQLCMD query `SELECT 1` succeeded.

### Configure and start

From the repository root, create a private local file **only if absent**:

```sh
(umask 077 && set -C && cat .env.example > .env)
```

Edit `.env` locally. Set `MSSQL_SA_PASSWORD` between the single quotes in
[the template](.env.example) using a unique password from a password manager.
Use at least eight characters with three of uppercase, lowercase, digits and
symbols. Set `MSSQL_PORT` to an available host port (default `1433`).
Only IPv4 loopback is published. Exported shell variables override the file.

Git ignores `.env`. Never share it, resolved Compose output or container
environment dumps. Docker administrators can read container environment
variables. Use quiet validation:

```sh
docker compose config --quiet
docker compose up -d --wait sqlserver
docker compose ps sqlserver
docker compose port sqlserver 1433
docker volume ls --filter label=com.docker.compose.volume=sqlserver-data
```

Wait for `healthy`. The health check runs a query inside the container.
To confirm connectivity and see the actual edition and build without
putting the password in command arguments:

```sh
docker compose exec -T sqlserver sh -c '
  SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -C -b -Q "SELECT 1; SELECT @@VERSION;"'
```

### Connect from VS Code

In Microsoft's **SQL Server (mssql)** extension, add a connection to
`127.0.0.1,1433` (replace 1433 with your host port). Choose SQL Login,
user `sa`, and database `master`. Enter the local password when prompted.
Keep encryption enabled and trust the self-signed server certificate for
this local connection only. Run `SELECT 1;` to check the published port.
Use the EF commands below to create the application database and schema;
do not create them manually.

### Stop and retain data

Run `docker compose stop sqlserver` to stop the service. Start it again
with the same `up` command. The restart policy respects a manual stop.
`docker compose down` removes the container and network but retains the
`sqlserver-data` named volume mounted at `/var/opt/mssql`. The initial
`sa` password persists there; editing `.env` alone does not rotate it.

**Data loss:** `docker compose down -v` deletes the named volume and all
databases stored in it. Do not use it for routine shutdown.

## Initialize the database and run the API

After building and starting SQL Server, run these commands from the root.
The [local helper](scripts/local-db.py) requires Python 3 and Docker Compose
(tested with v5.8.1). It captures Compose JSON privately, restores literal
dollar signs and passes the password and published port only in the child
environment. It never sources `.env`. Infrastructure uses
`SqlConnectionStringBuilder` for `127.0.0.1,<port>` and `ProductManagementDb`.
The helper deliberately selects local mode even if an external connection
is configured. Local `sa` and self-signed certificate trust are for development only.

```sh
infra=src/backend/ProductManagement.Infrastructure
api=src/backend/ProductManagement.Api
python3 scripts/local-db.py ef migrations script --project "$infra" --startup-project "$api"
python3 scripts/local-db.py ef database update --project "$infra" --startup-project "$api"
python3 scripts/local-db.py ef migrations list --project "$infra" --startup-project "$api"
python3 scripts/local-db.py ef migrations has-pending-model-changes --project "$infra" --startup-project "$api"
ASPNETCORE_ENVIRONMENT=Development python3 scripts/local-db.py run --project "$api" --no-build --no-launch-profile -- --urls http://localhost:5050
```

Open <http://localhost:5050/health>. This is a liveness check, not a SQL
probe. The API requires configuration but never migrates on startup. If
SQLCMD works inside the container but the host connection times out before
login, check Docker bridge and published-port connectivity, not the volume.

For an externally configured server, supply `ConnectionStrings__DefaultConnection`
through the environment (or `ConnectionStrings:DefaultConnection` through a
secure configuration provider). Run the commands with `dotnet` in place of
`python3 scripts/local-db.py`. Target `ProductManagementDb` on the host's
loopback port, or `sqlserver,1433` inside Compose. Keep secrets
out of command arguments and source control.

The [initial migration](src/backend/ProductManagement.Infrastructure/Persistence/Migrations/20261217200459_InitialCreate.cs)
is for development and assessment databases only, **not production**. It creates
the schema and eight fictional optical products with fixed UTC timestamps,
including a zero-stock objective. Migration history prevents repeat inserts
or recreation of deleted samples. Do not generate a new migration to set up
a checkout. For a subsequent model change, use the same shell variables:

```sh
python3 scripts/local-db.py ef migrations add DescribeChange --output-dir Persistence/Migrations --project "$infra" --startup-project "$api"
```

Review the generated code and SQL before applying. Rolling back the initial
migration drops the products table and sequence; back up data before any
destructive operation. Never restart the development sequence.

## Architecture and planned work

The C# 14 solution follows [ADR-001](docs/adr/001-clean-architecture.md).
The API composes Infrastructure and Application; Domain has no EF reference.
[ADR-002](docs/adr/002-product-id-generation.md) describes the non-cycling
100000–999999 sequence shared by writers. Its 900,000 allocations include
the seeds. Gaps consume capacity and deletion does not free IDs. The primary key
enforces uniqueness; a single additional index on Stock supports selective
range queries. It adds write cost on stock changes. A conventional name
index would not generally accelerate arbitrary substring matches.

[ADR-004](docs/adr/004-full-stack-compose.md) documents the container topology
and migration gate.

## Continuous integration

[CI](.github/workflows/ci.yml) runs on pushes and pull requests. The backend
job restores, builds, checks formatting and model drift, and runs unit and
SQL integration tests. The frontend job checks lint, formatting, production
build, unit tests and the isolated Chromium runner. The Compose job builds
the images and exercises startup, browser creation, API errors, SQL outage,
restart persistence and failed migration gating. Reports include TRX, JUnit
and failure diagnostics, not resolved Compose settings.

To run the [Compose smoke test](src/frontend/compose-smoke.mjs) locally after
the [Chromium prerequisites](#chromium-end-to-end-tests), run
`node src/frontend/compose-smoke.mjs` from the root. It needs working Docker
loopback publishing, not a running development stack. It generates a unique
project and password, ignores the local env file, discovers ephemeral ports
and removes only that project's containers, volume, network and local images.

See the [engineering standards](docs/development-standards.md),
[implementation plan](docs/implementation-plan.md) and
[project status](docs/project-status.md).

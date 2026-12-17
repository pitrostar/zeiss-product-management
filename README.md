# Product Management

A product and inventory management assessment for Carl Zeiss Vision International.
The .NET 10 backend supports product CRUD, inventory adjustments and queries
through Application services backed by SQL Server. Only the health endpoint
is available over HTTP.

## What works today

- `GET /health` returns HTTP 200 when the application is healthy. It does not
  probe a database.
- [Product](src/backend/ProductManagement.Domain/Products/Product.cs) validates
  creation, detail edits and stock adjustments in memory. It does not allocate
  IDs or persist changes. [Infrastructure](src/backend/ProductManagement.Infrastructure/Persistence)
  maps products with EF Core, including generated IDs and a shadow rowversion.
- xUnit v3 tests cover domain rules and exercise the health endpoint through
  the ASP.NET Core test host. Integration tests also exercise real SQL Server.
  Application tests use a controlled repository and clock. SQL tests cover
  generated IDs, optimistic edits and competing inventory adjustments.

## Product use cases (not HTTP endpoints)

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
  Future HTTP DTOs must distinguish missing required numbers from zero.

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

The SQL fixture shares one disposable SQL Server container across cases, with
a separate database per case. It never uses the application connection string.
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
python3 scripts/local-db.py run --project "$api" --no-build --no-launch-profile -- --urls http://localhost:5050
```

Open <http://localhost:5050/health>. This is a liveness check, not a SQL
probe. The API requires configuration but never migrates on startup. If
SQLCMD works inside the container but the host connection times out before
login, check Docker bridge and published-port connectivity, not the volume.

For an externally configured server, supply `ConnectionStrings__DefaultConnection`
through the environment (or `ConnectionStrings:DefaultConnection` through a
secure configuration provider). Run the commands with `dotnet` in place of
`python3 scripts/local-db.py`. Target `ProductManagementDb` on the host's
loopback port, or `sqlserver,1433` from a future Compose service. Keep secrets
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
100000–999999 sequence shared by writers. Gaps are normal. The primary key
enforces uniqueness; a single additional index on Stock supports selective
range queries. It adds write cost on stock changes. A conventional name
index would not generally accelerate arbitrary substring matches.

The [product routes](docs/requirements.md), HTTP binding, Problem Details
translation, OpenAPI, independent HTTP-host verification, Angular client,
full-stack Compose startup and dedicated migration runner remain planned.

See the [engineering standards](docs/development-standards.md),
[implementation plan](docs/implementation-plan.md) and
[project status](docs/project-status.md).

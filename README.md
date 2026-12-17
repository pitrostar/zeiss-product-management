# Product Management

A product and inventory management assessment for Carl Zeiss Vision International.
The backend currently includes a product domain model and an ASP.NET Core health endpoint.

## What works today

- `GET /health` returns HTTP 200 when the application is healthy. It does not
  probe a database.
- [Product](src/backend/ProductManagement.Domain/Products/Product.cs) validates
  creation, detail edits and stock adjustments in memory. It does not allocate
  IDs or persist changes.
- xUnit v3 tests cover domain rules and exercise the health endpoint through
  the ASP.NET Core test host. The Application unit test project is still empty.

## Build and test

Use the .NET 10 SDK selected by [global.json](global.json) (10.0.116 or a
compatible later patch in the same feature band). Initial restore needs access
to the NuGet packages. The current build and tests do not require Node.js,
Docker or SQL Server.

From the repository root:

```sh
dotnet restore ProductManagement.slnx
dotnet build ProductManagement.slnx --no-restore
dotnet test tests/ProductManagement.Domain.UnitTests --no-build --no-restore
dotnet test tests/ProductManagement.IntegrationTests --no-build --no-restore
dotnet format ProductManagement.slnx --verify-no-changes --no-restore
```

To try the API, start it locally and open <http://localhost:5050/health>:

```sh
dotnet run --project src/backend/ProductManagement.Api --no-build --no-launch-profile -- --urls http://localhost:5050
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
Later EF Core migrations will create the application database and schema;
do not create them manually.

### Stop and retain data

Run `docker compose stop sqlserver` to stop the service. Start it again
with the same `up` command. The restart policy respects a manual stop.
`docker compose down` removes the container and network but retains the
`sqlserver-data` named volume mounted at `/var/opt/mssql`. The initial
`sa` password persists there; editing `.env` alone does not rotate it.

**Data loss:** `docker compose down -v` deletes the named volume and all
databases stored in it. Do not use it for routine shutdown.

## Architecture and planned work

The C# 14 solution follows [ADR-001: Pragmatic Clean Architecture](docs/adr/001-clean-architecture.md).
Domain holds product business rules, Application will coordinate use cases, and
Infrastructure will supply persistence. The API composes these layers.

The [product API routes](docs/requirements.md) are planned, not exposed. EF Core
with SQL Server, an Angular 22/TypeScript client and full-stack Docker setup
are not yet available.

See the [engineering standards](docs/development-standards.md),
[implementation plan](docs/implementation-plan.md) and
[project status](docs/project-status.md).

# Product Management

A product and inventory management assessment for Carl Zeiss Vision International.
The current milestone is a buildable ASP.NET Core backend with a health endpoint.

## What works today

- `GET /health` returns HTTP 200 when the application is healthy. It does not
  probe a database.
- An xUnit v3 integration test exercises the endpoint through the ASP.NET Core
  test host. The Domain and Application unit test projects are empty.

## Build and test

Use the .NET 10 SDK selected by [global.json](global.json) (10.0.116 or a
compatible later patch in the same feature band). Initial restore needs access
to the NuGet packages. No Node.js, Docker or SQL Server setup is needed today.

From the repository root:

```sh
dotnet restore ProductManagement.slnx
dotnet build ProductManagement.slnx --no-restore
dotnet test tests/ProductManagement.IntegrationTests --no-build --no-restore
dotnet format ProductManagement.slnx --verify-no-changes --no-restore
```

To try the API, start it locally and open <http://localhost:5050/health>:

```sh
dotnet run --project src/backend/ProductManagement.Api --no-build --no-launch-profile -- --urls http://localhost:5050
```

## Architecture and planned work

The C# 14 solution follows [ADR-001: Pragmatic Clean Architecture](docs/adr/001-clean-architecture.md).
Domain will hold business rules, Application will coordinate use cases, and
Infrastructure will supply persistence. The API composes these layers.

Product CRUD, search, stock filtering and adjustments are planned. EF Core
with SQL Server, an Angular 22/TypeScript client and full-stack Docker setup
are not yet available.

See the [engineering standards](docs/development-standards.md),
[implementation plan](docs/implementation-plan.md) and
[project status](docs/project-status.md).

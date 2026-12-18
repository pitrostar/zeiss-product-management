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

Open [inventory](http://127.0.0.1:4200/products) or the
[API](http://127.0.0.1:5050/api/products). The example selects
`API_ENVIRONMENT=Assessment` for [Swagger UI](http://127.0.0.1:5050/swagger/index.html)
and [OpenAPI](http://127.0.0.1:5050/openapi/v1.json) without development
diagnostics. Omit that setting for Production with both routes disabled.

SQL must become healthy, then database-migration must exit **0** before
the API starts. The initial migration inserts eight samples only once.
[Readiness](http://127.0.0.1:5050/ready) checks SQL connectivity; [liveness](http://127.0.0.1:5050/health)
does not. Nginx serves Angular routes and proxies relative `/api` calls.

Use `docker compose logs --tail=80` for startup failures. Check the original
password, available memory and port conflicts before changing configuration.
`docker compose down` retains the named volume. Resume with the same project
name and the startup command above. Never remove the development volume.

## Supported functionality

### Angular client

Search by partial name, filter by inclusive stock range or combine both.
Dashboard totals always cover the full inventory. Low stock (1–5) is a display
label only. Open a product to inspect details, edit, confirm deletion or adjust
stock. The client refreshes after successful writes and preserves conflicting
drafts for review against the latest version.

### REST API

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

Create with a name (1–150 trimmed characters), optional description (up to
1,000), non-negative EUR price and non-negative integer stock. PUT accepts
name, description and price plus the latest Base64 `version`, never stock.
Only dedicated stock routes change inventory after creation. Invalid input
returns 400, missing products 404 and conflicts 409 with Problem Details.

## Architecture

The [modular monolith](docs/adr/001-clean-architecture.md) keeps business
rules in Domain. Application coordinates commands and queries through a
repository interface. Infrastructure implements it with EF Core Code First
and SQL Server. ASP.NET Core controllers translate HTTP requests and outcomes.
Angular 22 uses standalone components, Reactive Forms, Signals and RxJS.
The client preserves price tokens as text rather than JavaScript floats.
The API rejects lossy decimal conversion and values requiring rounding
before persistence as `decimal(18,2)`.

### Distributed identifiers

All instances share a [non-cycling SQL sequence](docs/adr/002-product-id-generation.md)
from 100000 to 999999. Inserts use the database default; a primary key and
range check enforce uniqueness and size. The 900,000 allocations include
seeds and gaps from failed writes or caching. Deletion never frees a number.
Monitor capacity: exhaustion returns 500 (`identifier_capacity_exhausted`),
not wraparound. Independent database copies do not coordinate IDs.

### Product use cases

A [conditional SQL update](docs/adr/003-stock-concurrency.md) applies a positive
quantity only if the resulting stock fits 0–2,147,483,647. The same transaction
reads the updated row before commit. PUT checks SQL Server `rowversion` even
for unchanged details; a stock change also invalidates stale drafts.

## Native development

Use the SDK in [global.json](global.json), Python 3, Node.js 24.24.0 and
npm 11.21.3. Configure the local password as above. Stop the full stack
before using its ports. From the root, start SQL only, then build, migrate
and start the API:

```sh
docker compose up -d --wait sqlserver
dotnet tool restore
dotnet restore ProductManagement.slnx
dotnet build ProductManagement.slnx --no-restore
api=src/backend/ProductManagement.Api
infra=src/backend/ProductManagement.Infrastructure
python3 scripts/local-db.py ef database update --project "$infra" --startup-project "$api"
ASPNETCORE_ENVIRONMENT=Development python3 scripts/local-db.py run --project "$api" --no-build --no-launch-profile -- --urls http://127.0.0.1:5050
```

In another terminal, run `cd src/frontend`, `npm ci` and `npm start`.
Open <http://localhost:4200/products>. The CLI proxies /api to port 5050.
For external SQL, configure `ConnectionStrings__DefaultConnection` securely
and replace `python3 scripts/local-db.py` with `dotnet`.

## Automated checks

### What the tests verify

After the restore and build above, run from the root. No running application
is required. Integration tests use disposable SQL Server via Docker with
Ryuk enabled. Two independent Kestrel processes verify ID allocation, stock
contention and stale edits against one database.

```sh
dotnet test ProductManagement.slnx --no-build --no-restore
dotnet format ProductManagement.slnx --verify-no-changes --no-restore
ConnectionStrings__DefaultConnection='Server=localhost;Database=ModelCheck;Integrated Security=true' dotnet ef migrations has-pending-model-changes --project src/backend/ProductManagement.Infrastructure --startup-project src/backend/ProductManagement.Api --no-build
git diff --check
```

To repeat only contention tests, run `dotnet test tests/ProductManagement.IntegrationTests --no-build --filter FullyQualifiedName~DistributedHttpTests`.

### Chromium end-to-end tests

From the root, with Docker running and port 14200 free:

```sh
cd src/frontend
npm ci
npm run build
npm run lint
npm run format:check
npm test -- --watch=false
npx playwright install chromium --only-shell
npm run test:e2e
```

Use `npm run test:e2e -- --repeat-each=2` for a repeat run. The runner
starts an isolated API, Angular proxy and migrated test database.
For the compiled stack, run `node src/frontend/compose-smoke.mjs` from
the repository root. It creates and removes its own Compose project and volume.

## Limitations and trade-offs

- [Compose](docs/adr/004-full-stack-compose.md) is for local evaluation:
  HTTP, no authentication, shared SQL administrator credentials and local
  certificate trust. Production needs TLS, access control and separate privileges.
- Lists are unpaginated. Dashboard and filtered reads may reflect different
  instants. DELETE is unconditional and can remove a recently changed row.
- Stock writes are not idempotent. After an uncertain response, reload and
  reconcile before submitting another adjustment. Never retry automatically.
- Browser coverage is Chromium only. Keyboard and mobile viewport tests do
  not replace assistive technology testing or a formal accessibility audit.

See [assessment compliance](docs/assessment-compliance.md), [verification
history](docs/project-status.md) and [v1.0.0 release notes](docs/release-notes.md).

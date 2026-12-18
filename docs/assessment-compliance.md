# Assessment compliance

The [mandatory requirements](requirements.md#mandatory-assessment-requirements)
are A-01 through A-17. Complete means implemented, not independently certified.
See [validation results and limits](project-status.md#sprint-10-validation).

All nine routes start at `/api/products` in [ProductsController](../src/backend/ProductManagement.Api/Products/ProductsController.cs).
Commands and queries below refer to [ProductCommands and ProductQueries](../src/backend/ProductManagement.Application/Products);
SQL operations are in [ProductRepository](../src/backend/ProductManagement.Infrastructure/Persistence/ProductRepository.cs).
HTTP test names are shortened to the method prefix in [ProductHttpTests](../tests/ProductManagement.IntegrationTests/Products/ProductHttpTests.cs).

| ID | Requirement and implementation | Automated verification | Status |
| --- | --- | --- | --- |
| A-01 | GET collection with stock → Queries.GetAllAsync | HTTP Queries: ordered seed IDs and balances | Complete |
| A-02 | POST collection → Commands.CreateAsync, SQL default ID | HTTP Crud: 201, Location and read-back | Complete |
| A-03 | GET /{id} → Queries.GetAsync | HTTP Crud: retrieve by Location and check missing row | Complete |
| A-04 | PUT /{id} → Commands.UpdateAsync | HTTP Crud: changed details, stale version rejection | Complete |
| A-05 | DELETE /{id} → Commands.DeleteAsync | HTTP Crud: 204, subsequent 404 and SQL absence | Complete |
| A-06 | POST /{id}/decrement-stock/{quantity} → Commands.DecrementStockAsync | HTTP Inventory: 200, depletion, rejected overdraft and read-back | Complete |
| A-07 | POST /{id}/add-to-stock/{quantity} → Commands.AddStockAsync | HTTP Inventory: 200, new balance, overflow rejection | Complete |
| A-08 | GET /search?name= → Queries.SearchAsync | HTTP Queries: internal substring, case, literal wildcards and no matches | Complete |
| A-09 | GET /stock-level?min=&max= → Queries.FilterAsync | HTTP Queries and Binding: inclusive, equal and invalid bounds | Complete |
| A-10 | [Sequence and key](adr/002-product-id-generation.md) in [InitialCreate](../src/backend/ProductManagement.Infrastructure/Persistence/Migrations/20261217200459_InitialCreate.cs) | [DistributedHttpTests](../tests/ProductManagement.IntegrationTests/Products/DistributedHttpTests.cs): two processes, 100 distinct six-digit IDs reconciled with SQL | Complete |
| A-11 | [Request binding](../src/backend/ProductManagement.Api/Products/ProductRequests.cs), Commands and [Product](../src/backend/ProductManagement.Domain/Products/Product.cs) enforce valid writes | HTTP Create and Update: missing fields, invalid values, lossy prices and unchanged state; Prices: exact round-trips at both limits | Complete |
| A-12 | Repository.Project includes stock in every list | HTTP Queries: compare all three lists including zero; Inventory: read back adjustments | Complete |
| A-13 | InitialCreate creates schema and inserts eight samples | [ProductPersistenceTests](../tests/ProductManagement.IntegrationTests/Persistence/ProductPersistenceTests.cs): fresh migration and no reseed after deletion | Complete |
| A-14 | [Angular inventory, dialogs, store and API service](../src/frontend/src/app/products) | [Playwright](../src/frontend/e2e/products.spec.ts): filters, CRUD, stale edit, stock, reload and API reads | Complete |
| A-15 | Domain invariants and Application use cases | [ProductTests](../tests/ProductManagement.Domain.UnitTests/Products/ProductTests.cs) and [ProductUseCaseTests](../tests/ProductManagement.Application.UnitTests/Products/ProductUseCaseTests.cs): boundaries, rejection, cancellation | Complete |
| A-16 | [Local startup and native instructions](../README.md) | [Compose smoke](../src/frontend/compose-smoke.mjs) exercises startup and persistence; manual host evidence in project status, not an automated check of the prose | Complete |
| A-17 | [Layered backend](../src/backend), strict Angular client and [engineering standards](development-standards.md) | Builds, format, ESLint, Prettier, unit, integration and browser suites; maintainability also reviewed manually | Complete |

## Outside the mandatory scope

- **Project decisions D-01–D-17:** field limits, EUR cents, normalization,
  UTC timestamps, duplicate names, sequence gaps, versioned detail edits,
  unconditional deletion, inclusive bounds and Problem Details are design
  choices. See the [contracts](requirements.md#project-decisions) and [ADRs](adr).
- **Recommendations:** R-01 OpenAPI is covered by [ApiContractTests](../tests/ProductManagement.IntegrationTests/Products/ApiContractTests.cs).
  R-02 [CI #1](project-status.md#remote-ci-verification) passed all three
  jobs on `main` at `2152d76`. A deliberately failing test has not been used
  to verify failure propagation.
- **Optional:** O-01 BDD was not adopted. Compose, dashboard totals,
  low-stock labels and browser automation supplement the assessment.

# Project status

Last reviewed: 2026-12-17

- **Current milestone:** Sprint 4 complete. Next: distributed HTTP verification.
- **Completed:** ZEISS-000 development environment, ZEISS-001 repository
  audit and stabilization, ZEISS-001-COMMIT initial Git history and ZEISS-002
  engineering standards and repository instructions.
- **Completed in Sprint 1:** ZEISS-003 [requirements and acceptance criteria](requirements.md),
  ZEISS-004 [Product entity](../src/backend/ProductManagement.Domain/Products/Product.cs)
  and ZEISS-005 [business rules and unit tests](../tests/ProductManagement.Domain.UnitTests/Products/ProductTests.cs).
- **ZEISS-006:** [Local SQL Server setup](../README.md#local-sql-server-zeiss-006)
  verified and approved.
- **Completed in Sprint 2:** ZEISS-007 EF Core persistence, ZEISS-008
  [sequence-backed identifiers](adr/002-product-id-generation.md) and ZEISS-009
  initial migration with eight assessment products.
- **Completed and approved in Sprint 3:** ZEISS-010 [Application contracts](../README.md#product-use-cases),
  ZEISS-011 product CRUD, ZEISS-012 [atomic inventory adjustments](adr/003-stock-concurrency.md)
  and ZEISS-013 partial name search and inclusive stock filtering.
- **Completed and approved in Sprint 4:** ZEISS-014 [REST controllers](../README.md#rest-api), ZEISS-015 HTTP validation
  and error translation, ZEISS-016 OpenAPI and ZEISS-017 HTTP integration tests.

## Verified build and tests

- **Sprint 4 agent verification:** SDK 10.0.116 restored tools and packages.
  All seven projects built with zero warnings and errors. All 101 tests
  passed (38 Domain, 25 Application, 38 integration; none failed or skipped).
  Formatting verification, EF model consistency and `git diff --check` passed.
  No migration changed. The API dependency audit reported no known vulnerabilities.
- **Sprint 3 agent verification:** SDK 10.0.116 restored tools and packages.
  All seven projects built before and after formatting with zero warnings
  and errors. All 90 cases passed (38 Domain, 25 Application, 27 integration;
  no failures or skips). Formatting verification, the EF model check and
  `git diff --check` passed. No migration changed.
- **Sprint 2 developer verification:** All 16 integration cases passed in 21.6 seconds
  with no failures or skips. The local EF migration listing succeeded, and
  VS Code retrieved all eight seeded products.
- **Sprint 2 agent verification:** With SDK 10.0.116, local tool and package restore
  succeeded and all seven projects built with zero warnings and errors.
  All 54 cases passed (38 Domain, 16 integration; no failures or skips).
  Formatting verification and `git diff --check` passed.

## Implemented functionality

Product creation, detail edits and stock adjustments enforce the local rules
in D-01 through D-05. Invalid arguments are rejected before mutation.
Stock operations distinguish insufficient stock from overflow. The caller
supplies UTC timestamps; equivalent normalized edits preserve the last update.
New products have a transient ID of zero.

The API startup registers controllers, Problem Details and health checks.
It composes scoped Application commands and queries with the SQL Server
repository and system clock without connecting or migrating at startup.
All nine product operations are available over HTTP. Development exposes
Swagger UI and one OpenAPI 3.1.1 document. Angular is not implemented.

## SQL Server development environment

Compose validation passed for the default and an alternate port and rejected
an empty password. The verified digest in [compose.yaml](../compose.yaml) pulled successfully.
SQL Server 2025 Enterprise Developer Edition reported RTM-CU11-GDR
(17.0.5075.4) on Linux x64, Ubuntu 24.04.5 LTS. Compose created the network
and persistent volume, published only 127.0.0.1:1433 and reported the
container healthy. The SQLCMD query `SELECT 1` succeeded.

## Persistence verification

EF Core 10.0.16 created the previously absent `ProductManagementDb`. History
records `20261217200459_InitialCreate`; repeated updates applied no migrations.
The eight expected names, prices and balances were present with unique IDs
100000–100007. SQL metadata confirmed a non-identity ID, a non-cycling
sequence at 100007, three trusted checks, a primary key and a stock index.
EF reported no pending model changes.

Testcontainers ran the pinned SQL Server image separately. Tests verified
fresh migrations, no reseeding after deletion, price precision, invalid
writes, 16 independent concurrent inserts, rowversion refresh and stale
update rejection. Only an isolated test sequence was advanced to 999999;
the next insert failed with SQL error 11728 without adding a row.

The developer resolved the VM's outbound UFW restrictions with scoped
exceptions, leaving UFW enabled. The standard Testcontainers workflow now
works without relays or host overrides. Docker events confirmed that Ryuk
started and both temporary containers were removed. The agent also verified
the migration history through the published SQL Server port.

The EF model check passed both with the optional local helper and with
`ConnectionStrings__DefaultConnection` alone. This checks model consistency,
not database connectivity.

## Sprint 3 repository verification

[Repository tests](../tests/ProductManagement.IntegrationTests/Persistence/ProductRepositoryTests.cs)
used independent contexts against disposable SQL Server databases. From 10
units, 20 competing decrements applied 10 and rejected 10, leaving zero.
From 10, all 100 additions succeeded, leaving 110. From three below the
integer limit, 3 of 12 additions succeeded and 9 overflowed without mutation.
Successful responses had distinct versions and matched every committed
balance. A racing edit did not overwrite stock. An injected read-back failure
rolled back the adjustment. Literal substring matching remained case-insensitive
on a case-sensitive column.

Docker events confirmed startup and removal of Ryuk and the test server.
Read-only checks before and after validation matched: initial migration,
eight products (100000–100007), identical SHA-256 of all ordered product rows
including versions, and sequence value 100007.

## Sprint 4 HTTP verification

[Seven HTTP scenarios](../tests/ProductManagement.IntegrationTests/Products/ProductHttpTests.cs)
used WebApplicationFactory and isolated, migrated SQL Server databases.
They verify all nine routes, Location and JSON contracts, persistence,
stale edits, inventory limits, search, filters, invalid requests and sequence
exhaustion. [Four contract cases](../tests/ProductManagement.IntegrationTests/Products/ApiContractTests.cs)
verify the OpenAPI document and UI, safe production failures, disabled
production documentation and client disconnects. Unexpected cancellation
on a live request returns a safe 500 with a trace ID, not 499.

A read-only local smoke test verified health, all four product GET operations,
Swagger UI and the nine-operation document. The development migration, eight
products, ordered row digest and sequence value 100007 matched the pre-test
snapshot. Docker events confirmed cleanup of the test SQL Server and Ryuk.

## Remaining verification

Single-host tests do not establish distributed HTTP identifier uniqueness
or stock behavior (ZEISS-018/019). A dedicated migration runner, Angular
and full-stack Compose startup remain planned. See the
[requirements](requirements.md) and [roadmap](implementation-plan.md).

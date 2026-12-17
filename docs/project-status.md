# Project status

Last reviewed: 2026-12-17

- **Current milestone:** Sprint 2 in progress.
- **Completed:** ZEISS-000 development environment, ZEISS-001 repository
  audit and stabilization, ZEISS-001-COMMIT initial Git history and ZEISS-002
  engineering standards and repository instructions.
- **Completed in Sprint 1:** ZEISS-003 [requirements and acceptance criteria](requirements.md),
  ZEISS-004 [Product entity](../src/backend/ProductManagement.Domain/Products/Product.cs)
  and ZEISS-005 [business rules and unit tests](../tests/ProductManagement.Domain.UnitTests/Products/ProductTests.cs).
- **ZEISS-006:** [Local SQL Server setup](../README.md#local-sql-server-zeiss-006)
  verified and approved.

## Verified build and tests

With SDK 10.0.116, restore succeeded and all seven projects built before and
after formatting with zero warnings and zero errors. All 38 xUnit v3 Domain
test cases and the single integration test passed, with no failures or skips.
The integration test verified HTTP 200 from `GET /health` in the test host.
Formatting verification and `git diff --check` passed. The Application unit test
project remains empty.

## Implemented functionality

Product creation, detail edits and stock adjustments enforce the local rules
in D-01 through D-05. Invalid arguments are rejected before mutation.
Stock operations distinguish insufficient stock from overflow. The caller
supplies UTC timestamps; equivalent normalized edits preserve the last update.
New products have a transient ID of zero.

The API startup registers controllers, Problem Details and health checks.
There are no product endpoints, application use cases, application database configuration
or Angular application.

## SQL Server development environment

Compose validation passed for the default and an alternate port and rejected
an empty password. The verified digest in [compose.yaml](../compose.yaml) pulled successfully.
SQL Server 2025 Enterprise Developer Edition reported RTM-CU11-GDR
(17.0.5075.4) on Linux x64, Ubuntu 24.04.5 LTS. Compose created the network
and persistent volume, published only 127.0.0.1:1433 and reported the
container healthy. The SQLCMD query `SELECT 1` succeeded.

## Remaining verification

The [requirements](requirements.md) separate assessment obligations from
project choices, including the proposed HTTP contracts. Database-generated
IDs, exhaustion handling and concurrent writes (D-06 through D-08) still need
implementation and tests against shared SQL Server. Domain tests do not prove
distributed uniqueness or protection against lost updates. See the
[roadmap](implementation-plan.md) for later work.

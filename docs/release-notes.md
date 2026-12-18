# v1.0.0

ZEISS-033 release notes. This version has not been tagged or published.

## Product and inventory management

- Manage products through Angular 22 or nine ASP.NET Core REST operations.
  Search by partial name, filter by inclusive stock range and view global totals.
- Create products with automatic six-digit IDs. Edit details with stale-write
  protection, confirm deletion and adjust stock without overdraft or overflow.
- Preserve exact EUR cents across the UI, JSON and SQL Server. The API now
  rejects prices that would silently round or underflow during JSON binding.

## Architecture and setup

The .NET 10 modular monolith uses EF Core Code First and SQL Server.
A shared non-cycling sequence allocates IDs. Conditional updates protect stock;
rowversion detects stale edits. [Compose](../README.md#run-the-complete-application)
starts SQL Server, runs migrations once per startup sequence, then starts the
API and Nginx. The initial migration inserts eight examples only once.
No new migration is needed for the price correction.

## Verification and limits

Local checks passed: 108 backend tests including distributed SQL scenarios,
34 frontend tests, four Chromium journeys, builds, formatting, EF model
consistency, ESLint and actionlint. See [assessment coverage](assessment-compliance.md).

[GitHub Actions CI #1](project-status.md#remote-ci-verification) passed on
`main` at `2152d76` in 4m 52s. The backend, frontend and Compose jobs all
passed, including the disposable full-stack smoke test.

On the [Ubuntu VM](project-status.md#ubuntu-host-and-disposable-compose-evidence),
the development stack passed host checks, but HTTP access to a new disposable
Compose bridge timed out. The remote pass does not resolve that VM limitation.

This is a local assessment configuration, not a secured deployment. IDs are
finite and unique within one database. Deletes are unconditional; stock
requests have no exactly-once guarantee. Lists are unpaginated. Browser
testing does not establish cross-browser support or WCAG conformance.

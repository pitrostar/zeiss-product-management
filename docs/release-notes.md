# v1.0.0 — draft for developer approval

Unreleased. No tag or publication has been authorized.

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
consistency, ESLint and actionlint. GitHub Actions has not run remotely.
The Ubuntu development stack passed host checks, but the separate disposable
Compose smoke timed out on host HTTP access. See [Sprint 10 evidence](project-status.md#sprint-10-validation)
for the separate disposable smoke result and [assessment coverage](assessment-compliance.md).

This is a local assessment configuration, not a secured deployment. IDs are
finite and unique within one database. Deletes are unconditional; stock
requests have no exactly-once guarantee. Lists are unpaginated. Browser
testing does not establish cross-browser support or WCAG conformance.

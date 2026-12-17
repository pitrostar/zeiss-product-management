# ADR-003: Conditional SQL Server stock adjustments

## Status

Accepted (Sprint 3, ZEISS-012).

## Context

[Requirements D-04, D-05, D-08 and D-13](../requirements.md) require positive
quantities, bounded inventory and a consistent result across independent
writers. Domain methods protect one object, not multiple database sessions.

## Decision

[ProductCommands](../../src/backend/ProductManagement.Application/Products/ProductCommands.cs)
validates a six-digit ID and a positive int quantity and supplies UTC time.
It sends a signed delta to the [repository](../../src/backend/ProductManagement.Infrastructure/Persistence/ProductRepository.cs).
Zero and int.MinValue are not representable adjustments and are rejected.
Do not read a balance in Application to decide whether to write.

Use one parameterized ExecuteUpdateAsync inside an explicit SQL Server
transaction (default READ COMMITTED). Match the primary key and require:

- Addition: Stock <= int.MaxValue - quantity.
- Decrement: Stock >= quantity.

Set Stock to Stock + delta and UpdatedAtUtc to the supplied instant in the
same statement. SQL Server changes the rowversion. Competing writes serialize
on the row and evaluate eligibility against the balance they can update.
The existing non-negative check remains a backstop. No schema change is needed.

For one affected row, read the DTO and shadow version in the same transaction,
then commit before returning. Another writer cannot change that row between
the write and this read. The response describes our committed adjustment, not
necessarily the latest state by delivery time. Bulk updates bypass tracking:
use a no-tracking projection, not Find or a cached entity. Repository inserts
and edits detach their entries after saving. Each concurrent operation needs
its own scope and context.

For zero affected rows, check existence by ID in the transaction. Absence at
that check means NotFound, including deletion since the rejected attempt.
Otherwise report StockOverflow or InsufficientStock according to direction.
This describes rejection at the write, not a promise about the later balance:
another adjustment can make a new request eligible. No write is committed on
this path. Disposal rolls back an uncommitted transaction, including on a
read-back failure. Propagate cancellation and unexpected exceptions. Never
automatically replay a delta after an ambiguous commit or connection failure.

Descriptive edits compare the canonical version before accepting a no-op
(the read is its decision point). For changes, EF also checks the expected
version in the UPDATE and writes only name, description, price and update
time. A racing change or deletion after loading yields ConcurrencyConflict.
Deletion itself is unconditional by ID: it can remove a newly changed product.

## Alternatives and consequences

- Unconditional read-modify-write loses updates; process locks do not cover
  independent hosts. Rowversion retries add contention and cannot safely
  resolve an unknown commit outcome.
- UPDATE ... OUTPUT could save a round trip but requires provider-specific
  SQL and duplicate mapping. The chosen EF approach holds write protection
  through one extra indexed read. Keep this transaction short.
- Serializable reads or explicit pre-locking increase blocking and are not
  needed for a single conditional mutation. The existence check intentionally
  does not guarantee a historical snapshot of a missing row.

[SQL Server tests](../../tests/ProductManagement.IntegrationTests/Persistence/ProductRepositoryTests.cs)
reconcile competing decrements, additions and overflow attempts with persisted
balances, distinct versions and returned snapshots. These are repository
checks, not distributed HTTP verification or exactly-once delivery.

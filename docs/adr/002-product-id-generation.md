# ADR-002: Distributed product identifier generation

## Status

Accepted

## Context

[Requirements A-02, A-10 and D-06/D-07](../requirements.md) require automatic
six-digit numeric IDs, unique even when separate application instances create
products concurrently. An unpersisted product can have ID zero. Deletion must
not put a number back into circulation, and IDs need not be consecutive.

## Decision

Use one SQL Server `int` sequence, `dbo.ProductIdSequence`, per shared database.
Start at 100000, increment by one, set minimum 100000 and maximum 999999,
and disable cycling. The default on `dbo.Products.Id` is
`NEXT VALUE FOR dbo.ProductIdSequence`, not IDENTITY. EF omits the transient
key from INSERT and reads the allocated ID back on successful SaveChanges.
Seeds use the same path. The primary key prevents duplicate rows and a check
constraint rejects out-of-range values even for explicit SQL writes.

All writers must use the same database and omit the ID. Independent database
copies do not coordinate allocations. Do not grant routine clients rights to
restart the sequence or insert arbitrary IDs: the primary key alone cannot
prevent deliberate reuse after deletion.

## Alternatives

- Random six-digit values can collide and increasingly require retries.
- Static counters and locks cannot coordinate processes or survive restarts.
- MAX(id) + 1 races, can reuse deleted IDs and would need serialization.
- IDENTITY can generate unique keys with a primary key, but does not directly
  express this bounded, non-cycling allocator. A separate allocation service
  would add an unnecessary network and availability dependency.

## Consequences

There are 900,000 possible allocations, including the eight samples. Deletions,
failed inserts, transaction rollbacks and lost cached values can leave gaps.
SQL Server allocates outside the transaction; never infer stock, row count or
commit order from an ID. Do not reseed or recycle IDs.

Monitor `sys.sequences` (current value, maximum and exhaustion) and plan a
requirements and schema change before the range runs out. After 999999,
the next allocation fails with SQL Server error 11728. EF retains the
SqlException inside DbUpdateException. Do not retry allocation blindly or
expose diagnostics to clients; safe HTTP translation is planned for ZEISS-015.

SQL Server tests exercise independent contexts, concurrent inserts, deletion
and isolated exhaustion. They do not replace the ZEISS-018 multi-host HTTP test.

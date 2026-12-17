# Development standards

**Required** rules apply when working on the relevant feature. **Guidance**
describes choices that depend on the problem. Examples illustrate engineering
trade-offs, not assessment requirements. See [project status](project-status.md)
for what actually exists and [agent instructions](../AGENTS.md) for the workflow.

## Architecture

**Required.** Follow [ADR-001](adr/001-clean-architecture.md). Keep a modular
monolith with dependencies pointing inward:

| Layer | Responsibility | Allowed direct project references |
| --- | --- | --- |
| Domain | Protect invariants on creation and every state change | None |
| Application | Coordinate use cases and define the interfaces they need | Domain |
| Infrastructure | Implement those interfaces, including persistence | Application, Domain |
| API | Bind HTTP input, call use cases, translate outcomes and wire services | Application, Infrastructure |

Keep web and persistence dependencies out of Domain. Do not query the database
from a controller. Validate input shape at the boundary, but enforce business
invariants even when a caller bypasses HTTP.

**Guidance.** Introduce an interface for a real boundary, not for every class.
Prefer a narrow operation that expresses intent over a generic CRUD repository.
Extract shared logic when the same rule must change in multiple places; similar
syntax alone does not establish a shared rule.

## C# and dependencies

**Required.** Use .NET 10 and C# 14 with [central build settings](../Directory.Build.props)
and [EditorConfig](../.editorconfig). Use file-scoped namespaces, braces and
explicit accessibility for non-interface members. Keep nullable analysis on;
represent legitimate absence in the type and check it before use.

- Use PascalCase for types, methods and properties, an I prefix for interfaces,
  camelCase for parameters and locals, and _camelCase for private instance fields.
- Name asynchronous methods with an Async suffix unless a framework determines
  the name. Await I/O and pass the caller's cancellation token through to the
  provider. Do not block on tasks.
- Inject dependencies through the composition root. Keep mutable domain state
  private and expose operations that preserve invariants.
- Put NuGet versions in [Directory.Packages.props](../Directory.Packages.props)
  and reference packages without versions in consuming projects. Justify new
  dependencies and review maintenance, license, vulnerabilities and transitive
  cost. Never disable checks or silence warnings to get a green build.

**Guidance.** Prefer `var` for built-ins and obvious initializers; otherwise
spell out the type. Prefer built-in APIs when they meet the need. Check service
lifetimes: a singleton must not capture a request-scoped database context.

## HTTP contracts and failures

**Required.** Design resource-oriented routes and use HTTP methods consistently
with their semantics. Document request and response shapes, status codes and
error cases with the endpoint. Keep contracts separate from storage models.
Use explicit request and response DTOs and map only allowed fields. Do not
bind client input directly to an entity or expose entities without an approved
exception. Verify mapping in tests, especially omitted and server-owned fields.

Represent expected failures such as insufficient stock as explicit use-case
outcomes. Translate them at the API boundary, not in Domain. Use consistent
Problem Details responses with safe client-facing messages. Keep unexpected
exceptions in the central exception pipeline; preserve diagnostic context and
never send stack traces, SQL or connection details to clients. Distinguish
request cancellation from server failure.

**Guidance.** Prefer simple manual mapping for small DTOs. For example, return
201 with a location for a created resource, 400 for malformed input, 404 for a
missing resource and 409 for a state conflict when appropriate to the approved
contract. Avoid catching exceptions unless translating a known failure, adding
useful context or recovering. Do not retry a stock delta blindly after an
ambiguous timeout: the first write may have succeeded.

## Persistence, migrations and integrity (planned)

**Required.** Keep EF Core SQL Server configuration in Infrastructure. Use
Code First migrations. Model nullability, lengths, keys, relationships and
constraints to match approved rules. Parameterize queries. Enforce identifier
uniqueness in SQL Server across all instances; neither a process-local lock
nor reading the largest ID can coordinate independent writers.

Protect stock at the write boundary. A stale read followed by an unconditional
write can lose an adjustment even when both inputs were valid. Ensure the
write cannot take stock below zero, enforce a database check constraint and
handle failed writes explicitly. Make multi-write business operations atomic.

Review migration SQL and data-loss risks before applying it. Test migration
from an empty database and, when available, the previous schema. Document
recovery for destructive changes.

**Assessment requirement:** “Implement database seeding to populate the database with initial data for testing.”

Use deterministic, non-sensitive sample data for development and testing.
Repeated seeding must not create duplicates. Keep these samples separate
from any reference data required for production and out of production databases.

**Guidance.** Consider a non-cycling sequence plus a unique constraint once
identifier bounds, representation, gaps and exhaustion behavior are agreed.
A sequence alone does not prevent duplicate manual inserts. For stock, consider
a single conditional update and check the affected row count, or use optimistic
concurrency with explicit conflict handling. Test with separate connections.
Use no-tracking projections for read-only lists where useful. Prefer a single
migration runner over racing application instances at startup.

## Angular and TypeScript (planned)

**Required.** Use Angular 22 standalone components, feature folders, strict
TypeScript, Reactive Forms and typed HttpClient contracts. Keep HTTP calls
outside presentation components. Validate form input for feedback without
making the browser the authority on business rules.

Provide responsive layouts and distinct loading, empty, success and error
states. Use semantic controls, programmatic labels, keyboard navigation,
visible focus and accessible validation messages. Do not rely on color alone.
Preserve input after recoverable failures and prevent duplicate submissions
while a write is pending.

**Guidance.** Use Signals for local derived state and RxJS for streams such as
changing search terms where stale reads should be cancelled. Do not assume
cancelling an HTTP request undoes a write. Add a global store only if shared
state and lifecycle complexity justify it. Check narrow screens and keyboard
focus after navigation, dialogs and errors.

## Automated tests

**Required.** Ship relevant tests with behavior. Use xUnit v3 with Arrange,
Act, Assert for backend tests. Cover success, boundaries, invalid input and
meaningful failures. Avoid test order dependencies, sleeps and assertions
that only reproduce the implementation.

| Scope | Evidence |
| --- | --- |
| Domain | Exercise invariants directly, including unchanged state after rejection. |
| Application | Check orchestration, cancellation and failure propagation with controlled dependencies. |
| API | Exercise real routing, binding, serialization and error handling through the test host. |
| SQL Server | Verify migrations, constraints, sequences, transactions and contention on the real provider, not EF Core InMemory. |
| Client | Check forms, API integration, view states and recovery; exercise key journeys end to end. |

For ID tests, issue simultaneous requests from independent application
instances sharing one database and compare returned and persisted IDs. For
stock tests, coordinate competing writers, record accepted changes and check
that final stock equals initial stock plus accepted deltas, with no negative
quantity. Isolate each test's data without isolating the competing writers
from each other.

**Guidance.** Name tests by operation, scenario and outcome. Control time
through an injected `TimeProvider` for time-dependent behavior. Prefer a
regression test that fails before the fix to a coverage-only assertion.

## Logging, configuration and security

**Required.** Use structured message templates, UTC timestamps and safe
diagnostic fields. Log unexpected failures once at the handling boundary.
Never log secrets, tokens or raw sensitive payloads. Validate required
configuration early; separate non-sensitive defaults from environment-specific
values. Use environment variables, .NET user secrets or approved secret storage.
Do not commit credentials, private keys or local authentication settings.

**Guidance.** Include a trace identifier so a safe error response can be
correlated with server logs. Use least-privilege database access and separate
migration rights from normal runtime rights where practical. Review new files
explicitly: ignore rules do not protect tracked files.

## Git and review

**Required.** Use English Conventional Commits with an imperative subject,
for example `docs(architecture): explain layer boundaries`. Keep changes
coherent; include related tests. Explain why in the body when the trade-off
is not obvious. Review individual paths before staging. Agents must follow
the [Git approval rules](../AGENTS.md).

**Guidance.** Choose the scope by affected area, not ticket number. Split
independently reviewable changes, not implementation steps.

### Code review checklist

- [ ] Does the change meet the approved criteria without adding unrelated scope?
- [ ] Are dependencies inward, invariants protected and failure outcomes clear?
- [ ] Are API compatibility, mappings, accessibility and client states covered where relevant?
- [ ] Are migrations safe and concurrent operations verified on the target provider?
- [ ] Do meaningful tests, build, formatting and applicable security checks pass?
- [ ] Have tracked and new files been reviewed for secrets, generated output and unrelated edits?
- [ ] Are documentation, validation evidence and remaining limitations current?

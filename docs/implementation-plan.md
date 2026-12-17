# Implementation plan

Deliver a working product and inventory flow before polishing tooling. This
is a proposed sequence, not official acceptance criteria. ZEISS-003 must
establish approved requirements and reconcile scope and priorities before
feature implementation. See [project status](project-status.md) for progress
and [development standards](development-standards.md) for implementation rules.

- **P0 — mandatory for the proposed baseline:** working features, evidence of
  correctness and reproducible delivery. Approved requirements take precedence.
- **P1 — recommended engineering improvements:** automate repeatable checks
  and improve handoff without delaying the core flow.
- **P2 — optional enhancements:** additional examples, broader browser coverage
  or performance profiling only after P0 is reliable and scope is approved.

Dependencies use the numeric suffix of each ZEISS task. Rows are planning
units, not commits. Combine related work into independently testable changes
when useful. Add tests and validation alongside features; later test milestones
close gaps rather than defer coverage.

## 1. Foundation and scope

| Task | Priority | Depends on | Deliverable |
| --- | --- | --- | --- |
| ZEISS-000 Development environment setup | P0 | — | Working toolchain for the foundation |
| ZEISS-001 Repository audit and stabilization | P0 | 000 | Buildable solution and health smoke test |
| ZEISS-001-COMMIT Establish initial Git history | P0 | 001 | Reviewed backend and architecture baseline commits |
| ZEISS-002 Engineering guidelines and AGENTS.md | P0 | 001-COMMIT | Shared instructions, standards, roadmap, status and consolidated settings |
| ZEISS-003 Requirements and acceptance criteria | P0 | 002 | Approved scope, examples, constraints and acceptance checks |

**Milestone:** reproduce the clean build and health test. Resolve ambiguous
rules with the developer and trace each approved requirement to planned evidence.

## 2. Domain and storage

| Task | Priority | Depends on | Deliverable |
| --- | --- | --- | --- |
| ZEISS-004 Product domain entity | P0 | 003 | Encapsulated product model for approved fields |
| ZEISS-005 Domain business rules and unit tests | P0 | 004 | Invariants verified at valid and invalid boundaries |
| ZEISS-006 SQL Server development environment | P0 | 003 | Reproducible local SQL Server and connectivity check |
| ZEISS-007 EF Core persistence configuration | P0 | 005, 006 | Infrastructure context and mapped constraints |
| ZEISS-008 Distributed six-digit ID generation | P0 | 007 | Database-backed allocation and defined exhaustion behavior |
| ZEISS-009 Database migrations and seeding | P0 | 008 | Reviewed schema migration and repeatable approved seed data |

**Milestone:** run domain tests, migrate a fresh SQL Server database and
verify constraints and repeatable setup. Check identifier boundaries against
the approved interpretation of six digits.

## 3. Use cases and HTTP delivery

| Task | Priority | Depends on | Deliverable |
| --- | --- | --- | --- |
| ZEISS-010 Application contracts and abstractions | P0 | 005 | Use-case inputs, outcomes and persistence interfaces |
| ZEISS-011 Product CRUD use cases | P0 | 009, 010 | Create, retrieve, update and delete with tested failure paths |
| ZEISS-012 Atomic stock operations | P0 | 011 | Concurrent-safe adjustments that cannot make inventory negative |
| ZEISS-013 Product search and stock filtering | P0 | 011 | Queries matching approved search and filter semantics |
| ZEISS-014 REST API controllers | P0 | 012, 013 | Thin HTTP adapters and explicit DTOs |
| ZEISS-015 Validation and error handling | P0 | 014 | Consistent validation and safe Problem Details responses |
| ZEISS-016 OpenAPI documentation | P1 | 015 | Discoverable request, response and error contracts |

**Milestone:** exercise a complete product lifecycle and rejected requests
through HTTP. Compare results with approved examples and run both unit suites.

## 4. Backend verification

| Task | Priority | Depends on | Deliverable |
| --- | --- | --- | --- |
| ZEISS-017 Integration tests | P0 | 015 | Repeatable API-to-SQL Server scenarios |
| ZEISS-018 Distributed ID concurrency tests | P0 | 008, 017 | Independent hosts writing unique IDs to the same database |
| ZEISS-019 Stock concurrency tests | P0 | 012, 017 | Competing writes reconciled against persisted stock |

**Milestone:** repeat contention tests on SQL Server. Check for duplicate
IDs, lost adjustments and negative balances, not just successful HTTP responses.

## 5. Angular client

| Task | Priority | Depends on | Deliverable |
| --- | --- | --- | --- |
| ZEISS-020 Angular application foundation | P0 | 003 | Buildable standalone Angular 22 client with strict TypeScript |
| ZEISS-021 Product API client and state management | P0 | 015, 020 | Typed requests and observable UI states |
| ZEISS-022 Product inventory dashboard | P0 | 021 | Responsive inventory list, search and stock filters |
| ZEISS-023 Product creation and editing | P0 | 022 | Reactive forms connected to the API |
| ZEISS-024 Product details and deletion | P0 | 022 | Details view and deletion flow |
| ZEISS-025 Stock adjustment interactions | P0 | 022 | Adjustments with server-confirmed balances |
| ZEISS-026 Frontend validation and error handling | P0 | 023, 024, 025 | Accessible feedback and recovery from failed operations |
| ZEISS-027 Frontend automated tests | P1 | 026 | Consolidated component, form and client regression coverage |

**Milestone:** build and test the client, then check keyboard and narrow-screen
flows against the API, including empty results, conflicts and network failures.

## 6. Delivery

| Task | Priority | Depends on | Deliverable |
| --- | --- | --- | --- |
| ZEISS-028 End-to-end tests | P1 | 017, 026 | Automated browser coverage of key journeys |
| ZEISS-029 Full-stack Docker configuration | P0 | 009, 015, 026 | Repeatable database, API and client startup |
| ZEISS-030 GitHub Actions CI pipeline | P1 | 017, 020 | Automated builds and available tests, expanded as suites land |
| ZEISS-031 Final documentation | P0 | 029 | Verified setup, validation, design rationale and limitations |
| ZEISS-032 Final code review | P0 | 018, 019, 031 | Review findings resolved or disclosed; approved scope checked |
| ZEISS-033 Release v1.0.0 | P0 | 032 | Developer-authorized release of the reviewed revision |

**Milestone:** rehearse delivery from a clean checkout. Validate core journeys
even if optional automation is deferred. Promote any required P1 or P2 work
to a release dependency when requirements are approved.

## Technical risks

| Risk | Mitigation |
| --- | --- |
| Ambiguous identifier range, leading zeros, gaps or exhaustion | Settle representation and limits in 003; test first, last and exhausted allocation. |
| Race conditions hidden by one process or a fake database | Use independent hosts, separate connections and a shared real database. |
| Schema or seed drift between environments | Verify clean installation and upgrade paths with repeatable data setup. |
| Client and server disagree on validation or stale stock | Check shared examples through HTTP and refresh authoritative state after conflicts. |
| Tooling consumes time needed for submission | Prove the P0 flow early and defer optional work before cutting correctness checks. |

## Final delivery checklist

- [ ] Trace approved requirements to working behavior and evidence.
- [ ] Verify documented setup, migration and full-stack startup from a clean checkout.
- [ ] Pass warning-free builds, formatting, relevant test suites and concurrency checks.
- [ ] Exercise the main user journeys and accessible error recovery end to end.
- [ ] Review dependencies, security, secrets, generated files and the final diff.
- [ ] Confirm documentation, status, deferred work and known limitations are accurate.
- [ ] Obtain explicit developer approval before release or Git publication.

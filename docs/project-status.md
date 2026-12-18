# Project status

Last reviewed: 2026-12-18

- **Current milestone:** ZEISS-031 and ZEISS-032 approved, including the price correction.
  ZEISS-033: [v1.0.0 release notes](release-notes.md) finalized. No tag or publication.
- Sprint 9 (ZEISS-029–030) complete and approved.
  [ADR-004](adr/004-full-stack-compose.md) records the accepted
  [Compose](../compose.yaml) topology. The [GitHub Actions workflow](../.github/workflows/ci.yml)
  passed on GitHub in [CI #1](#remote-ci-verification).
- Sprint 8 complete and approved (ZEISS-027–028).
  Sprint 7 is integrated (ZEISS-022–026).
  Sprint 6 (ZEISS-020 and ZEISS-021) is integrated.
- **Sprint 5 complete and approved:**
  ZEISS-018 covers distributed identifiers and ZEISS-019 covers stock concurrency.
- **Completed:** ZEISS-000 development environment, ZEISS-001 repository
  audit and stabilization, ZEISS-001-COMMIT initial Git history and ZEISS-002
  engineering standards and repository instructions.
- **Completed in Sprint 1:** ZEISS-003 [requirements and acceptance criteria](requirements.md),
  ZEISS-004 [Product entity](../src/backend/ProductManagement.Domain/Products/Product.cs)
  and ZEISS-005 [business rules and unit tests](../tests/ProductManagement.Domain.UnitTests/Products/ProductTests.cs).
- **ZEISS-006:** [Local SQL Server setup](../README.md#native-development)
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

- **Sprint 5 agent verification:** SDK 10.0.116 restored tools and packages.
  Both builds passed with zero warnings and errors. All 107 tests passed
  (38 Domain, 25 Application, 44 integration; no failures or skips).
  Formatting verification, EF model consistency and `git diff --check` passed.
  No migrations changed. The six distributed suite cases passed again separately.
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
All nine product operations are available over HTTP. Development and Assessment expose
Swagger UI and one OpenAPI 3.1.1 document. Angular provides a responsive inventory dashboard and product dialogs.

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

## Sprint 5 independent-process verification

The [distributed suite](../tests/ProductManagement.IntegrationTests/Products/DistributedHttpTests.cs)
used two Production Kestrel processes per concurrency case. Both had to read
the same unique marker from a fresh, migrated SQL Server database before
writes. For example, the repeat creation run used PIDs 20307 and 20335 on
loopback ports 39789 and 33661. See [test workflow](../README.md#what-the-tests-verify).

- All 100 creates returned 201, usable Locations and distinct six-digit IDs.
  Cross-host reads and the full persisted ID/name set matched.
- Of 20 decrements from 10, ten succeeded and ten returned 409
  `insufficient_stock`, leaving zero. All 100 additions from 10 succeeded,
  leaving 110. Three of 12 additions near the limit succeeded; nine returned
  409 `stock_overflow`, leaving 2147483647. Every committed balance and
  distinct refreshed version was accounted for.
- After a stock change on the other host, a stale edit returned 409
  `concurrency_conflict` without changing details. The refreshed edit
  succeeded and preserved stock at 11.
- An unmarked database failed startup verification. The regression test
  confirmed process exit after disposal. All 11 repeat PIDs were gone.
  Docker events confirmed removal of both test servers and both Ryuk instances.

**Development database:** Before and after the resumed validation, the
migration, eight seeds (100000–100007) and ordered row SHA-256 matched
Sprint 4. The cached sequence was already at 100049 before this run and
remained there, not at the earlier 100007. SQL Server had restarted between
checks. A cache gap is possible under [ADR-002](adr/002-product-id-generation.md);
the cause was not established. No sequence reset was performed.

## Sprint 6 validation

The [Angular shell and products feature](../src/frontend/src/app) use standalone
components, Material, strict TypeScript and SCSS. Start the API, then run
`npm ci` and `npm start` from `src/frontend`. The development proxy forwards
`/api/**` to `http://127.0.0.1:5050`. The nine-operation client keeps EUR
prices exact. Signals expose feature state; switchMap cancels stale reads,
and successful writes reload the active filters. See [client setup and
decisions](../README.md#angular-client).

- Baseline matched main at 9311dbe (17 commits). Backend build: zero warnings
  and errors; 38 Domain, 25 Application and 44 integration tests passed.
- npm install and clean npm ci passed with zero reported vulnerabilities.
  Optional WASM tooling had a transitive emnapi peer conflict under
  `--strict-peer-deps`; standard npm resolution needed no overrides.
  npm also warned about deprecated dts-resolver and unapproved install scripts.
- Production build, ESLint, Prettier and all 16 Vitest tests passed.
- Browser rendered eight development products and refreshed via keyboard.
  Proxied GETs for list, ID 100000, search (ens) and stock (25–25) returned
  200. No development writes or sequence resets. Client writes tested with
  mocked HTTP only.

## Sprint 7 validation

- Clean baseline: main had 20 commits; HEAD was 8668c15. All 16 original
  frontend tests passed before changes. Backend results above are historical.
- Dashboard totals use unfiltered inventory. Reactive Material dialogs keep
  exact EUR text, compare stale drafts against a fresh version and require
  a fresh balance after uncertain stock writes. See [UX decisions](../README.md#angular-client).
- npm ci (prefer-offline), production build, ESLint, Prettier and all 29
  frontend tests passed, including 13 new mocked HTTP and UI cases.
- Browser checks used intercepted GET fixtures on port 4217 because the API
  was unavailable on 5050. Checked desktop, 768px and 390px layouts, keyboard
  opening, dialog labelling and Escape focus restoration. No development writes.
- Still verify with assistive technology and exercise real API workflows,
  concurrent edits and stock recovery against an isolated database in E2E.

## Sprint 8 validation

- Clean baseline: main and worktree at e66c753 (23 commits); 29 frontend
  tests passed before edits. Backend rerun: 38 Domain, 25 Application and
  44 integration tests passed (107 total).
- ZEISS-027: 34 frontend cases passed after adding failed post-delete refresh,
  repeated version conflict and exact draft price checks, plus uncertain
  decrement recovery after 408, 503 and malformed success responses. A
  missing, invalid or wrong-product balance no longer confirms a stock write.
  npm ci, production build, ESLint and Prettier passed.
- ZEISS-028: [setup and repeat command](../README.md#chromium-end-to-end-tests).
  Playwright 1.66.1, Chromium, Angular CLI, Kestrel and disposable migrated
  SQL Server. Unique marker verified directly and through the temporary proxy;
  no development settings passed to Kestrel. All four scenarios passed twice
  (8/8) after disabling live reload, which interrupted an initial run during
  source edits. Covers all nine operations, inclusive and combined searches,
  global totals, exact cents after reload, stale edit reconciliation, competing
  decrement, cancellation, deletion and API read-back.
- Final fresh run: 4/4 passed. No test processes or containers remained.
  Read-only hashes of development product rows and sequence state matched
  before and after the browser runs.
- Checked named controls, Enter, Tab, Escape, dialog focus and restoration,
  linked validation feedback and 375 × 740 layout. No assistive technology,
  other engines, physical devices or formal WCAG audit. Transport ambiguity
  is mocked. Docker may publish the Ryuk cleanup helper beyond loopback.

## Sprint 9 validation

- Clean baseline: local main and worktree at 5199172 (26 commits).
  SDK 10.0.116 restored tools and packages. Build passed with no warnings
  or errors using disabled build servers after a stalled shared build.
  Formatting and EF model checks passed. All 107 tests passed (38 Domain,
  25 Application, 44 integration). No EF migration or business rules changed.
- Node 24.24.0 and npm 11.21.3: clean install, production build, ESLint,
  Prettier, 34 unit tests and four isolated Chromium tests passed with
  Ryuk enabled for disposable SQL Server. TRX and JUnit output verified.
- Compose 5.8.1: checked default loopback mappings and empty password
  rejection. Built the images and started a unique disposable project with
  ephemeral ports and a password containing dollar, semicolon and quote
  characters. Verified eight initial products, Assessment Swagger/OpenAPI,
  a Chromium search and creation on the compiled SPA, deletion and uncached
  proxied 404 Problem Details. With SQL stopped, liveness stayed 200 and
  readiness returned 503. Recreating containers retained the new product,
  did not restore the deleted seed and disabled Swagger in Production.
  Incorrect migration credentials returned exit 1 and left the API unstarted.
  Disposable containers, networks and volumes were removed. The development
  container ID, start time, volume, product count and checksum, and sequence
  state matched the read-only baseline.
- The [host smoke command](../src/frontend/compose-smoke.mjs) timed out on
  published HTTP ports. A standalone Nginx control accepted loopback TCP
  but returned no HTTP bytes. The stack checks above used a temporary
  Playwright container on the disposable bridge instead. No firewall changes.
- actionlint 1.7.9 passed locally during Sprint 9.

## Sprint 10 validation

Reviewed main at d745d19 (29 commits, four accepted ADRs). ZEISS-031
consolidates setup and links each A requirement to evidence. ZEISS-032
found one material defect: decimal binding accepted 1e-40 on POST (201)
and an amount just above 1 on PUT (204), losing nonzero digits. Both HTTP
cases failed before the fix. Request binding now compares the original JSON
number with the decimal value. Both return 400 without changing stored data.

- Tool and solution restore passed. Build: zero warnings or errors. Formatting
  and EF model checks passed. All 108 tests passed (38 Domain, 25 Application,
  45 integration), including multi-host races. POST and PUT round-tripped
  zero, 1.2300, 123e-2 and the maximum 9999999999999999.99 through SQL.
- npm ci reported zero vulnerabilities, a transitive deprecation and install
  script warnings. Production build, ESLint, Prettier, 34 unit tests and four
  isolated Chromium journeys passed. Chromium passed again after the fix.
- Local actionlint 1.7.9 and Git whitespace checks passed. No tracked local
  environment file, credentials, private keys, generated output or test logs
  found. All 29 existing commit subjects follow Conventional Commits.

### Ubuntu host and disposable Compose evidence

The developer restored connectivity on the Ubuntu VM by updating its
bridge-specific UFW rule and recreating the SQL Server container to restore
the missing service DNS alias. This required no application change and is
not an installation step. Read-only checks during review confirmed the
running development stack: SQL Server, API and frontend healthy, migration
exit 0, HTTP 200 on /health, /ready, /api/products and Nginx /products,
and eight products. This stack predates the price fix.

Two separate smoke runs built the revised images in unique disposable
projects. Both reached healthy services and migration exit 0 but did not
complete the host HTTP checks. The retry timed out before the seed check
completed. The development bridge result does not establish access to a
new bridge. No firewall or development database changes were made.
Persistence, outage and migration-failure evidence above is from Sprint 9,
not a new pass.

### Remote CI verification

The developer confirmed that GitHub Actions CI #1 passed on `main` at
`2152d76` in 4m 52s. The [workflow](../.github/workflows/ci.yml) at that
revision requires all three jobs to pass:

| Job | Result | Checks |
| --- | --- | --- |
| `backend` | Passed | .NET build, formatting, EF model, unit and SQL Server integration tests |
| `frontend` | Passed | ESLint, Prettier, production build, unit tests and Chromium E2E |
| `compose` | Passed | Image builds and disposable full-stack smoke test |

The remote Compose pass verifies the stack on the GitHub runner. It does
not establish published-port access to new bridges on the Ubuntu VM.

# Repository instructions

## Project overview

This project is a product and inventory management application. Its intended
architecture pairs an Angular client with an ASP.NET Core Web API and uses
EF Core with SQL Server for persistence. Consult [project status](docs/project-status.md)
for current implementation progress.

## Source of truth

In descending order:

1. [Assessment requirements](docs/requirements.md#mandatory-assessment-requirements) (ZEISS-003).
2. Approved ADRs, starting with [ADR-001](docs/adr/001-clean-architecture.md).
3. [Engineering standards](docs/development-standards.md).
4. The approved task and its acceptance criteria.

Never invent requirements. Report conflicts with requirements or ADRs before
proceeding. The [roadmap](docs/implementation-plan.md) is not a specification.

## Architecture rules

Keep the pragmatic modular monolith, not microservices.

- Domain references no other layer, EF Core, ASP.NET Core or infrastructure packages.
- Application depends on Domain and owns use cases and abstractions.
- Infrastructure implements Application abstractions and may reference Domain.
- API composes Application and Infrastructure. Keep controllers thin: no
  business rules or direct persistence access.

Avoid generic repositories and unnecessary framework abstractions.

## Engineering principles

Apply SOLID, KISS, DRY and YAGNI. Separate concerns, invert dependencies,
encapsulate behavior, make invariants explicit and validate early. Prefer the
simplest correct solution. Add packages, frameworks, services or patterns only
for a demonstrated need.

## Backend rules

- Use .NET 10, C# 14, nullable references, explicit access modifiers and
  file-scoped namespaces. Follow [.editorconfig](.editorconfig).
- Inject dependencies. Use async I/O and propagate `CancellationToken`.
- Use explicit HTTP DTOs. Do not expose domain entities without approved justification.
- Log structured events. Use UTC timestamps and inject `TimeProvider` for
  testable time-dependent business behavior.
- Manage versions in [Directory.Packages.props](Directory.Packages.props),
  never on `PackageReference`. Do not suppress warnings, analyzers or security
  checks to pass a build.

## Persistence rules

Use EF Core Code First migrations and SQL Server constraints. Guarantee
distributed ID uniqueness in the database, never with static counters,
process-local locks or `MAX(id) + 1`. Protect concurrent stock changes from
lost updates and never allow negative inventory. Verify before claiming support.

## Frontend rules

Use Angular 22 standalone components organized by feature, strict TypeScript,
Reactive Forms and HttpClient. Use Signals and RxJS where appropriate; justify
global state libraries with actual complexity. Build accessible, responsive
views with explicit loading, empty, success and error states.

In `src/frontend`, run `npm ci` then `npm start` with the API on
`http://127.0.0.1:5050`. Keep the CLI proxy and relative `/api` URLs.
Keep HTTP and exact decimal price conversion in ProductApiService under
`src/app/products`. Use ProductsStore for cancelable queries and refresh
after confirmed writes. Never automatically replay a stock delta.
Keep dashboard totals independent of filters. Low stock (1–5) is presentation only.
Preserve drafts on conflicts and require review against a fresh version.
Use mocked HTTP or disposable databases for UI write tests.

## Testing rules

Add meaningful deterministic tests with each change, not coverage filler.
Use xUnit v3 and Arrange, Act, Assert for backend tests. Cover normal cases,
boundaries, invalid input and relevant failures.

Test sequences, transactions and concurrency against SQL Server, not EF Core
InMemory. Check ID uniqueness across independent app instances sharing one
database. Check concurrent stock operations for lost updates and negative stock.

## Task workflow

1. Read relevant instructions and documentation.
2. Inspect the existing implementation and working tree.
3. Identify scope and acceptance criteria.
4. Report material assumptions or conflicts.
5. Implement the smallest coherent change.
6. Add or update relevant tests.
7. Run applicable validation.
8. Review the diff and untracked files.
9. Update project status when appropriate.
10. Report actual results and propose a commit message.
11. Wait for explicit developer approval before committing. Do not start unrelated work.

## Git rules

Use English Conventional Commits: `type(scope): imperative description`.
Explain motivation, design implications or implementation details in the body
when useful. Keep commits coherent, normally pairing functionality with tests.
Never manufacture intermediate commits, dates, authorship or history.

Stage only reviewed, relevant paths, never indiscriminately. Require explicit
developer approval to commit, push, amend, rebase, rewrite history or change
Git identity.

## Security rules

Never commit credentials, secrets, tokens, private keys or machine-specific
authentication settings. Use environment variables, user secrets or approved
local secret storage. Never print secrets in logs, terminals or reports.
Do not access unrelated repositories or credentials. Obtain explicit approval
before changing global machine configuration.

## Container and CI checks

Keep the existing SQL service and project-scoped volume. Never run destructive
tests or volume removal on development. Use the [full-stack instructions](README.md#run-the-complete-application)
and keep migration execution separate from API startup. Never dump resolved
Compose settings. After frontend and Chromium setup run
`node src/frontend/compose-smoke.mjs` from the root for disposable stack checks.
Keep CI credentials ephemeral, Ryuk enabled and artifacts free of secrets.
Validate workflow edits with actionlint. Local checks do not establish remote CI success.

## Validation commands

Run from the repository root. Full integration tests require local Docker
for a disposable SQL Server, not a running Compose stack. The integration
suite covers HTTP and OpenAPI contracts and automatically starts two
loopback Kestrel processes for concurrency tests. Keep Ryuk enabled.
See [test scopes and repeat command](README.md#what-the-tests-verify).
Keep write tests on isolated databases; use only read-only requests for
development smoke checks.
The model check uses the local Compose settings described in [README](README.md) (or use plain
`dotnet ef` with an external connection string).

```sh
dotnet tool restore
dotnet restore ProductManagement.slnx
dotnet build ProductManagement.slnx --no-restore
dotnet test tests/ProductManagement.Domain.UnitTests --no-build --no-restore
dotnet test tests/ProductManagement.Application.UnitTests --no-build --no-restore
dotnet test tests/ProductManagement.IntegrationTests --no-build --no-restore
dotnet format ProductManagement.slnx --verify-no-changes --no-restore
python3 scripts/local-db.py ef migrations has-pending-model-changes --project src/backend/ProductManagement.Infrastructure --startup-project src/backend/ProductManagement.Api --no-build
git diff --check
git status --short --untracked-files=all
```

From `src/frontend`, run `npm ci`, `npm run build`, `npm run lint`,
`npm run format:check` and `npm test -- --watch=false`. For
[Chromium E2E](README.md#chromium-end-to-end-tests), install the matching
browser with `npx playwright install chromium --only-shell`, then use
`npm run test:e2e` or append `-- --repeat-each=2`. Keep port 14200 free.
Use local Docker with Ryuk enabled; never substitute development URLs or
credentials. Preserve the disposable migrated SQL fixture, clean API
environment and marker checks through both Kestrel and the Angular proxy.
[Sprint 8 validation](docs/project-status.md#sprint-8-validation): 107 backend,
34 frontend and four Chromium cases passed; Chromium repeat passed 8/8.
Keep ambiguous stock outcomes mocked; keyboard and viewport checks are not
a formal accessibility audit.
Only report success for commands actually run and completed successfully.

## Definition of done

Meet acceptance criteria and respect layer boundaries. Build without new
warnings, pass relevant tests and verify formatting. Review changes, update
necessary documentation and exclude secrets and unrelated artifacts. Report
remaining risks and limitations and propose a descriptive commit message.
Completion does not authorize a commit.

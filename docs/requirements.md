# Product and inventory requirements

ZEISS-003 records the developer's architecture review of the Carl Zeiss
assessment. **A** identifies mandatory assessment requirements. The assessment
leaves product fields, relationships, architecture and UI design open to
reasonable choices. **D** records project decisions and proposed contracts,
not stakeholder confirmations. **R** and **O** are recommendations and options.
IDs are stable; verification below is planned unless [project status](project-status.md)
records a result.

## Mandatory assessment requirements

Verify each route through HTTP integration tests against known data. For writes,
read back the product or check its absence; for queries, compare the complete
result set with expected matches and non-matches.

| ID | Method and route | Acceptance criterion |
| --- | --- | --- |
| A-01 | `GET /api/products` | List products with available stock. |
| A-02 | `POST /api/products` | Create a valid product with an automatically assigned ID. |
| A-03 | `GET /api/products/{id}` | Retrieve the product identified by the requested ID. |
| A-04 | `PUT /api/products/{id}` | Update the identified product with valid values. |
| A-05 | `DELETE /api/products/{id}` | Remove the identified product. |
| A-06 | `POST /api/products/{id}/decrement-stock/{quantity}` | Decrease stock by the quantity and return HTTP 200 on success. |
| A-07 | `POST /api/products/{id}/add-to-stock/{quantity}` | Increase stock by the quantity and return HTTP 200 on success. |
| A-08 | `GET /api/products/search?name={name}` | Return products matching a partial name, including a substring inside a name. |
| A-09 | `GET /api/products/stock-level?min={min}&max={max}` | Return products in the specified stock range. |

| ID | Acceptance criterion | Planned verification |
| --- | --- | --- |
| A-10 | Generated identifiers are unique six-digit numbers, even with simultaneous application instances. | Create concurrently from independent hosts sharing SQL Server; compare returned and persisted IDs, digit counts and distinct counts. |
| A-11 | Validate required fields and values on creation and update; invalid requests make no changes. | Domain tests and HTTP tests for missing and invalid fields with read-back. |
| A-12 | Every product list includes available stock. | Check A-01, A-08 and A-09 after adjustments, including a zero balance. |
| A-13 | EF Core Code First migrations create the schema; seeding populates initial test data. | Migrate an empty database, seed and query known products. |
| A-14 | An Angular frontend consumes the API, allows interaction with product data and reflects product and stock changes. | Exercise create, edit and stock adjustments in a browser; compare displayed results with API reads after reload. |
| A-15 | Meaningful unit tests exercise business behavior. | Review boundary and failure assertions and run the unit suites. |
| A-16 | Documentation explains how to run locally. | Follow the README from a clean checkout and exercise the running application. |
| A-17 | Deliver clean, executable, maintainable and testable code. | Build, format-check, run tests and review against the [engineering standards](development-standards.md). |

## Project decisions

### Product model and inventory

| ID | Acceptance criterion | Planned verification |
| --- | --- | --- |
| D-01 | Name is a required string of 1–150 characters after trimming. Duplicate names are allowed. | Domain tests for blank, trimmed and boundary names; persist two same-name products. |
| D-02 | Description is an optional string. Trim both ends, map empty or whitespace-only text to null and allow at most 1,000 characters after normalization. | Domain tests for null, whitespace and lengths 1,000 and 1,001. |
| D-03 | Price is a decimal in EUR from 0 to 9,999,999,999,999,999.99 inclusive, fitting SQL decimal(18,2). Reject values requiring rounding; trailing zeros are harmless. | Domain tests for both limits, out-of-range values, 1.230 and 1.231; SQL round-trip tests. |
| D-04 | CreatedAtUtc is a caller-supplied UTC DateTimeOffset and never changes. UpdatedAtUtc is nullable and initially null. Set it to the supplied UTC time on a change. Reject non-zero offsets. Normalized details equal to current values are a no-op, preserving the previous timestamp. | Domain tests with fixed times, including a no-op after a change. |
| D-05 | Stock is an int, initially non-negative. Adjust by strictly positive quantities only. Reject decrements below zero and additions above int.MaxValue. Every rejected operation preserves all fields and timestamps. | Domain tests for zero, exact depletion, maximum, overflow and insufficient stock; compare full state before and after rejection. |
| D-06 | Id is an int. Zero is reserved for transient entities. The database assigns 100000–999999 inclusive; no application random generation, static counters or locks. | Domain creation test; later test SQL constraints, boundary IDs and A-10. |
| D-07 | Proposed allocator: non-cycling SQL Server sequence with database uniqueness enforcement. Gaps are acceptable. Do not intentionally reuse deleted IDs. Exhaustion must fail without wrapping. | On an isolated database, delete and recreate, allocate the last ID, then check controlled failure and unchanged rows. |
| D-08 | Protect stock writes at the database boundary against lost updates and negative balances. | Race independent SQL Server connections; reconcile final stock with accepted deltas and check competing decrements cannot overdraw. |

### Implemented HTTP contracts

The [REST API](../README.md#rest-api) implements the following decisions.
The HTTP 200 success codes in A-06 and A-07 are mandatory. POST and PUT
reject unsupported JSON fields. PUT requires the latest opaque Base64
`version`, including for a no-op. Both stock bounds must be present.
Omitting the name query is invalid; an explicit blank name returns an empty
array. See [HTTP tests](../tests/ProductManagement.IntegrationTests/Products)
for response bodies, headers and persisted state.

| ID | Acceptance criterion | Example check |
| --- | --- | --- |
| D-09 | Successful GET returns 200 with a product by ID or an array for lists. Empty searches return 200 with an empty array. | Query a known ID and a name with no matches. |
| D-10 | POST accepts name, optional description, price and stock; return 201 with a Location header. Required values must distinguish omission from explicit zero. | Follow Location; accept zero price and stock but reject either missing. |
| D-11 | PUT updates name, optional description and price only; return 204. ID is immutable. Only dedicated stock routes change stock after creation so stale edit forms cannot overwrite inventory. | Edit details and confirm ID and stock are unchanged; reject an omitted price. |
| D-12 | DELETE performs a hard delete and returns 204. | Verify row removal and a subsequent 404. |
| D-13 | Prefer the updated product in successful stock responses. Insufficient stock or overflow returns 409. | Compare a successful balance with GET; check rejected operations do not write. |
| D-14 | Name search is case-insensitive and partial. Stock bounds are inclusive, non-negative and ordered min ≤ max. | Match “ens” in “LENS”; include both endpoints and equal bounds; reject negative or reversed ranges. |
| D-15 | Invalid input returns 400 with Problem Details; missing product returns 404. | Send a blank name, zero adjustment and unknown product ID separately. |
| D-16 | Edits use optimistic concurrency with a persistence-managed version token. Concurrent modification conflicts return 409. | Submit two edits using the same version; the stale edit cannot overwrite the first. |
| D-17 | Unexpected failures return safe 500 responses. Identifier exhaustion is a controlled server failure with safe details and diagnostic logging. | Simulate a fault and exhaust the allocator; inspect responses for leaks and logs for diagnostics. |

## Recommended engineering improvements

| ID | Recommendation | Verification |
| --- | --- | --- |
| R-01 | Publish an OpenAPI description of product contracts. | Compare documented routes and responses with HTTP tests. |
| R-02 | Automate build, formatting and test checks in CI. | Confirm a failing test fails the workflow. |

## Optional enhancements

| ID | Option | Verification |
| --- | --- | --- |
| O-01 | BDD testing is optional in the assessment. | If adopted, execute a scenario such as rejecting a decrement above available stock. |

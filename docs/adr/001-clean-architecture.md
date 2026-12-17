# ADR-001: Pragmatic Clean Architecture

## Status

Accepted

## Context

The application requires a maintainable and testable backend
for product and inventory management.

## Decision

Use a modular monolith with four layers:

- Domain
- Application
- Infrastructure
- API

Dependencies point towards the application core.

Business rules remain independent of infrastructure and
presentation concerns.

## Alternatives Considered

- Single-project layered architecture.
- Vertical Slice Architecture.
- Microservices.

## Consequences

### Positive

- Clear separation of responsibilities.
- Improved testability.
- Independent business rules.
- Explicit dependency boundaries.

### Negative

- Additional projects and configuration.
- Some overhead for a small application.

## Constraints

Avoid unnecessary abstractions and infrastructure complexity.
Introduce design patterns only when they provide clear value.

# 1. Layered architecture with four projects

Date: 2026-12-14 · Status: accepted

## Context
The app has business rules (risk rules), several front ends (MVC pages, a Blazor dashboard, an integration API)
and two data access styles (EF Core and Dapper). These should not leak into each other.

## Decision
Split into Domain, Application, Infrastructure and Web. Dependencies point inwards: Domain has no framework
dependencies, Application depends only on Domain and an `IApplicationDbContext` interface, Infrastructure
implements persistence and reporting, Web composes everything.

## Consequences
- Risk rules are plain C# and are unit tested without a database.
- The same command handler serves MVC, Blazor and background jobs, so access checks live in one place.
- More projects than a small app strictly needs. For a team codebase this pays off; a tiny tool could start as one project.

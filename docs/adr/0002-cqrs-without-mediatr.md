# 2. CQRS with a small in-house dispatcher

Date: 2026-12-14 · Status: accepted

## Context
Reads (lists, dashboards, reports) and writes (alerts, notes, imports) have different needs: reads want
projections and `AsNoTracking`, writes want validation and a single unit of work. MediatR is the usual
library for this but has required a commercial licence for business use since version 13.

## Decision
Use `ICommand<T>` / `IQuery<T>` with one handler each, resolved by a ~40 line `Dispatcher` from DI.
No pipeline behaviours yet.

## Consequences
- No licensing question and nothing hidden: the whole mechanism is readable in one file.
- Cross-cutting behaviours (logging, validation) would need decorators if the app grows. Migrating to
  MediatR or a source-generated mediator later only changes the dispatcher and handler base types.

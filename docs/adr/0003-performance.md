# 3. Performance: measure first, then cache, compress and index

Date: 2026-12-14 · Status: accepted

## Context
With the default 90 demo students every page takes a few milliseconds, so problems only show at
realistic scale. I seeded 5,000 students (150,000 attendance rows, 3,300 alerts) with
`DEMO_STUDENTS=5000 docker compose up` and measured with `scripts/measure-pages.sh`
(40 warm requests per page, median and p95, Brotli accepted) and MiniProfiler (admin only).

## Findings and decisions
| Finding | Change |
|---|---|
| Reports ran two cohort-wide aggregate queries on every view | `CachedReportingService` decorator, `IMemoryCache`, 5 minutes. Reports change only when nightly data changes. |
| Student list rendered one pagination link per page (200 links, 41 KB) | Windowed pagination: first, last and current ±2 |
| Dashboard rendered every open alert (115 KB with 3,300 alerts) | First 50, "Show 50 more" on demand |
| Dynamic HTML and JSON were sent uncompressed | Response compression, Brotli (fastest level) then gzip. Static files were already pre-compressed by `MapStaticAssets`. |
| `OFFSET` paging sorted by surname on every request | Index `(IsActive, LastName, FirstName)` matching the query |
| Every SQL statement was logged at Information level in production | `Microsoft.EntityFrameworkCore.Database.Command` set to Warning |

## Results (5,000 students, local Docker, SQL Server 2022)
| Page | Before median / p95 | After median / p95 | Transfer before → after |
|---|---|---|---|
| /Students | 12.7 / 16.0 ms | 6.1 / 7.3 ms | 41.4 KB → 2.5 KB |
| /Students?page=2 | 16.6 / 20.4 ms | 9.4 / 10.1 ms | 41.3 KB → 2.5 KB |
| /Students/Details/20 | 9.9 / 11.9 ms | 7.9 / 10.2 ms | 7.4 KB → 2.5 KB |
| /Reports | 34.5 / 38.5 ms | 1.9 / 2.3 ms (cache hit, 0 SQL queries) | 6.6 KB → 2.1 KB |
| /dashboard | 20.1 / 22.1 ms | 15.6 / 17.7 ms | 115.2 KB → 5.7 KB |

The background risk assessment for 5,000 students takes about 1.6 s (batches of 200, two flat projections per batch).

## Trade-offs
- Report figures can be up to 5 minutes old. Acceptable for management information; the dashboard is not cached.
- Compression over HTTPS can expose secrets in a response to BREACH-style attacks when the same response also
  reflects attacker-controlled input. Pages here reflect only the search term, and the risk was accepted for this
  demo. In production I would exclude pages that carry tokens from compression or rely on the platform's front end.
- In-memory cache is per instance. With more than one instance, switch the decorator to `IDistributedCache` (Redis).

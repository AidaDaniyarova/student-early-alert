# Student Early Alert

[![CI](https://github.com/AidaDaniyarova/student-early-alert/actions/workflows/ci.yml/badge.svg)](https://github.com/AidaDaniyarova/student-early-alert/actions/workflows/ci.yml)
[![Deploy](https://github.com/AidaDaniyarova/student-early-alert/actions/workflows/deploy.yml/badge.svg)](https://github.com/AidaDaniyarova/student-early-alert/actions/workflows/deploy.yml)

A web application that helps university personal tutors spot students who may be struggling, using
attendance and assessment data, so support can be offered early rather than after a module is failed.

Built with **ASP.NET Core MVC (.NET 10), Entity Framework Core, SQL Server and ASP.NET Identity**.
All people and data in the demo are synthetic.

**Live demo:** https://student-early-alert-3d19cd.azurewebsites.net (Azure App Service + Azure SQL, free tier,
so the first request after a quiet period can take up to a minute while the database wakes up).
Sign in as `tutor1@demo.local`, `support@demo.local` or `admin@demo.local`, password `Demo!2026`.

![Tutor dashboard](docs/screenshots/dashboard.png)

## What it does

- **Tutor dashboard (Blazor Server):** live view of open alerts for a tutor's own tutees, filter by severity,
  acknowledge or resolve in place, auto-refresh every minute. Support staff see the whole cohort and can re-run the assessment.
- **Student page (MVC):** alerts, attendance and marks per module, and tutor notes from meetings.
- **Reports:** attendance by module (ranked) and students at risk by programme, written in T-SQL and run with Dapper.
- **Integration API:** minimal API with Swagger UI at `/swagger` to import attendance from another system and read a student's open alerts.
- **Background job:** re-assesses every student on start-up and every 6 hours; alerts that no longer apply resolve themselves.
- **Data protection:** students who leave are made read only, and after the retention period (6 years by default)
  their record is anonymised and tutor notes are deleted. See [ADR 4](docs/adr/0004-data-protection.md).
- Tutors see their own tutees only (checked on the server for every action); student support staff and admins see the whole cohort.
- A rule-based risk engine raises alerts with a severity and a plain-English reason:
  - `CONSECUTIVE_ABSENCE`: 3 or more unauthorised absences in a row in a module
  - `LOW_ATTENDANCE`: attendance below 70% (high risk below 50%); authorised absences are excluded
  - `MISSED_SUBMISSION`: a coursework deadline passed with no submission
  - `LOW_MARK`: marked work below the 40% pass mark

## Architecture

```
src/
  EarlyAlert.Domain          Entities and the risk rules (no framework dependencies)
  EarlyAlert.Application     CQRS: commands and queries with one handler each, dispatched via DI
  EarlyAlert.Infrastructure  EF Core DbContext (SQL Server), migrations, demo seeder, Dapper reporting queries
  EarlyAlert.Web             MVC views, Blazor Server dashboard, minimal API, background worker, SASS styles
tests/
  EarlyAlert.Tests           xUnit: risk rules and query handlers (SQLite in-memory)
```

Data model highlights: unique indexes on natural keys (student number, module code per year),
check constraints on marks, weights and year of study, enums stored as `tinyint`, and indexes that
match the main access paths (tutor to tutees, student to open alerts).

## Run locally

With Docker (SQL Server 2022 + app, demo data seeded on start):

```bash
docker compose up --build
# open http://localhost:8080
```

Demo accounts (password `Demo!2026`): `tutor1@demo.local`, `support@demo.local`, `admin@demo.local`.

Try the API: open http://localhost:8080/swagger, use "Try it out" with the header
`X-Api-Key: local-demo-key` (set with `API_KEY` in docker compose), for example:

```bash
curl -H "X-Api-Key: local-demo-key" http://localhost:8080/api/v1/students/2600001/alerts
```

Without Docker: start SQL Server on `localhost:1433`, then `dotnet run --project src/EarlyAlert.Web`
(the Development settings migrate and seed automatically).

## Performance

Measured at 5,000 students before and after tuning (details, method and trade-offs in
[ADR 3](docs/adr/0003-performance.md)):

| Page | Median before | Median after | Transfer before → after |
|---|---|---|---|
| Student list | 12.7 ms | 6.1 ms | 41.4 KB → 2.5 KB |
| Reports | 34.5 ms | 1.9 ms | 6.6 KB → 2.1 KB |
| Tutor dashboard | 20.1 ms | 15.6 ms | 115.2 KB → 5.7 KB |

Changes: report caching (decorator over the Dapper service), Brotli/gzip response compression, windowed
pagination, a covering index for the student list, and quieter SQL logging. MiniProfiler shows timings and
every SQL statement to admins (`/profiler/results-index`).

## Deployment

```
push to main ──► CI (build, tests, migrations check, Docker smoke test)
                  └─ on success ──► Deploy
                                     ├─ image: build and push to ghcr.io
                                     └─ azure: dotnet publish ──► App Service (OIDC login) ──► /health smoke test
```

- **Hosting:** Azure App Service (Linux, F1 free) and Azure SQL Database (serverless, free offer). Both cold-start
  after idle time, so the first request of the day can take a while.
- **No stored cloud secrets:** GitHub Actions signs in to Azure with OpenID Connect; the SQL connection string and
  API key live only in App Service configuration.
- **Infrastructure:** [`infra/azure-setup.sh`](infra/azure-setup.sh) creates everything with the Azure CLI
  (run it once in Azure Cloud Shell). Schema changes ship as EF Core migrations applied on start-up.

## Architecture decisions

- [ADR 1: layered architecture](docs/adr/0001-layered-architecture.md)
- [ADR 2: CQRS without MediatR](docs/adr/0002-cqrs-without-mediatr.md)
- [ADR 3: performance](docs/adr/0003-performance.md)
- [ADR 4: personal data and retention](docs/adr/0004-data-protection.md)

## Tests and CI

```bash
dotnet test
```

GitHub Actions runs on every push and pull request: build with warnings as errors, tests,
a check that the EF model has no unmigrated changes, and a Docker smoke test that starts the
full stack against SQL Server and calls `/health`.

## Roadmap

- [x] Step 1: solution structure, data model, migrations, roles, Docker, CI
- [x] Step 2: alert generation and tutor notes (commands), Blazor Server tutor dashboard, import Web API, Dapper/T-SQL reports, SASS
- [x] Step 3: performance (caching, compression, MiniProfiler), deploy to Azure App Service + Azure SQL with CD
- [x] Step 4: documentation (architecture decisions, GDPR data handling), screenshots, live demo link

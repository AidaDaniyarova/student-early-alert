# Student Early Alert

[![CI](https://github.com/AidaDaniyarova/student-early-alert/actions/workflows/ci.yml/badge.svg)](https://github.com/AidaDaniyarova/student-early-alert/actions/workflows/ci.yml)

A web application that helps university personal tutors spot students who may be struggling, using
attendance and assessment data, so support can be offered early rather than after a module is failed.

Built with **ASP.NET Core MVC (.NET 10), Entity Framework Core, SQL Server and ASP.NET Identity**.
All people and data in the demo are synthetic.

![Tutor dashboard](docs/screenshots/dashboard.png)

## What it does

- **Tutor dashboard (Blazor Server):** live view of open alerts for a tutor's own tutees, filter by severity,
  acknowledge or resolve in place, auto-refresh every minute. Support staff see the whole cohort and can re-run the assessment.
- **Student page (MVC):** alerts, attendance and marks per module, and tutor notes from meetings.
- **Reports:** attendance by module (ranked) and students at risk by programme, written in T-SQL and run with Dapper.
- **Integration API:** minimal API with Swagger UI at `/swagger` to import attendance from another system and read a student's open alerts.
- **Background job:** re-assesses every student on start-up and every 6 hours; alerts that no longer apply resolve themselves.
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
- [ ] Step 3: performance (caching, compression, MiniProfiler), deploy to Azure App Service + Azure SQL with CD
- [ ] Step 4: documentation (architecture decisions, GDPR data handling), screenshots, live demo link

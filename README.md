# XYZ Events – Event Management System

Full-stack **.NET 8** capstone: a secure event registration platform that replaces Excel/email/Teams tracking with
roles, JWT login, capacity-controlled booking (with waitlist) and reports.

![CI](https://github.com/<your-username>/<your-repo>/actions/workflows/ci.yml/badge.svg)

## Features

| Module | What it does |
|---|---|
| **Users & roles** | Self-registration, login, password reset, profile update, change password. Roles: **SuperAdmin**, **Organiser**, **Participant**. JWT bearer auth + ASP.NET Core Identity, account lockout after 5 failed logins. |
| **Events** | Create / edit / delete drafts, **publish**, cancel, categories (Conference, Training, Workshop, Webinar, Hackathon, Cultural), status lifecycle (Draft → Published → Cancelled / Completed). |
| **Bookings** | Book a seat, cancel, booking history. **No duplicates** (unique index), **capacity enforced**, automatic **waitlist** with promotion when a seat frees up or capacity is raised. |
| **Notifications** | In-app: booking confirmation, waitlist promotion, cancellation alerts, event reminders (background service). |
| **Reports** | Dashboard (events, bookings, fill-rate, by-category, top events, users by role), per-event attendance report + CSV export, attendance check-in. |

Who can do what:

| | Participant | Organiser | SuperAdmin |
|---|:-:|:-:|:-:|
| Browse / book / cancel own bookings | ✅ | ✅ | ✅ |
| Create, edit, publish, cancel own events | | ✅ | ✅ (any event) |
| View participants, mark attendance, dashboard | | ✅ (own events) | ✅ (all) |
| Manage users and roles | | | ✅ |

## Architecture

```
src/
  EventManagement.Domain          Entities + rules (Event, Booking, Notification), enums, roles. No dependencies.
  EventManagement.Application     Use cases (services), DTOs, repository/UoW interfaces. Depends on Domain only.
  EventManagement.Infrastructure  EF Core DbContext, repositories, Unit of Work, Identity, JWT, seeding.
  EventManagement.Api             Controllers, middleware, DI, Swagger, health check, and the SPA in wwwroot/.
tests/EventManagement.Tests       xUnit: domain, services (fakes), persistence (SQLite in-memory).
```

Details and key decisions: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Run locally

Prerequisite: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
dotnet run --project src/EventManagement.Api
```

Open **http://localhost:5080** (app) or **http://localhost:5080/swagger** (API docs).
Development mode uses SQLite (`eventmanagement.db`), creates the schema, seeds roles and demo data automatically.

| Role | Email | Password |
|---|---|---|
| Super Admin | admin@xyzevents.com | Admin@12345 |
| Organiser | organiser@xyzevents.com | Demo@12345 |
| Participant | participant@xyzevents.com | Demo@12345 |

(Demo passwords exist only in `appsettings.Development.json`; production has no default credentials.)

```bash
dotnet test        # unit + persistence tests
```

## Configuration (no secrets in git)

| Setting (env var form) | Purpose |
|---|---|
| `Jwt__Key` | **Required.** JWT signing key, ≥ 32 chars. Auto-generated only in Development. |
| `Seed__AdminEmail`, `Seed__AdminPassword` | First Super Admin (created only when both are set). |
| `Database__Provider` | `Sqlite` (default) or `SqlServer` (Azure SQL). |
| `ConnectionStrings__Default` | Connection string for the chosen provider. |
| `Auth__ExposeResetToken` | `true` only in dev: returns the reset token instead of emailing it. |
| `Swagger__Enabled`, `Cors__Origins__0` | Optional. |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | Enables Application Insights when set. |

## CI/CD

* [`ci.yml`](.github/workflows/ci.yml) – every push/PR: restore → build (Release) → test → upload results/coverage → publish artifact. Fails on test failure.
* [`deploy-azure.yml`](.github/workflows/deploy-azure.yml) – on merge to `main`: build + test → deploy to Azure App Service → `/health` smoke test.

Azure setup: [docs/AZURE_DEPLOYMENT.md](docs/AZURE_DEPLOYMENT.md). Git workflow: [docs/GIT_WORKFLOW.md](docs/GIT_WORKFLOW.md). Demo script: [docs/DEMO_SCRIPT.md](docs/DEMO_SCRIPT.md).

## API overview

`POST /api/auth/register|login|forgot-password|reset-password` · `GET/PUT /api/auth/me` · `POST /api/auth/change-password`
`GET /api/events` · `GET /api/events/{id}` · `POST /api/events` · `PUT /api/events/{id}` · `POST /api/events/{id}/publish|cancel|book` · `DELETE /api/events/{id}` · `GET /api/events/{id}/participants`
`GET /api/bookings/mine` · `DELETE /api/bookings/{id}` · `POST /api/bookings/{id}/attendance`
`GET /api/reports/dashboard` · `GET /api/reports/events/{id}/attendance[.csv]`
`GET/POST /api/users` · `PUT /api/users/{id}/role|active` · `GET /api/notifications` · `POST /api/notifications/{id}/read` · `GET /health`

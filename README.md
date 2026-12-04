# XYZ Events – Event Management System


## Problem Statement

XYZ Events Pvt Ltd managed event registrations manually using Excel sheets, emails and Teams messages. This caused
duplicate registrations, no seat or capacity control, no secure login or roles, and difficulty in tracking participants
and generating reports. This project replaces that process with a digital Event Management System.

## Features

- **User management** – registration, login, password reset, profile update, JWT authentication, role-based authorization
- **Roles** – Super Admin, Event Organiser, Participant
- **Event management** – create, edit, delete, publish and cancel events; categories; capacity tracking; status lifecycle (Draft, Published, Cancelled, Completed)
- **Booking management** – register for an event, cancel a booking, booking history, duplicate-booking prevention, capacity validation, automatic waitlist with promotion when a seat becomes free
- **Notifications** – booking confirmation, waitlist promotion, cancellation alerts and event reminders (in-app)
- **Reports** – dashboard (events, bookings, fill rate, category and top-event charts), per-event attendance report with CSV export, attendance check-in

### Role permissions

| Action | Participant | Organiser | Super Admin |
|---|:-:|:-:|:-:|
| Browse events, book and cancel own bookings | Yes | Yes | Yes |
| Create, edit, publish and cancel events | – | Own events | All events |
| View participants, mark attendance, dashboard | – | Own events | All events |
| Manage users and roles | – | – | Yes |

## Tech Stack

| Layer | Technology |
|---|---|
| Frontend | HTML, CSS, JavaScript single-page app (role-based UI), served by the API |
| Backend | ASP.NET Core 8 Web API, Clean Architecture |
| Authentication | JWT bearer tokens + ASP.NET Core Identity |
| Data | Entity Framework Core, Repository + Unit of Work pattern, SQLite (development) / SQL Server (production) |
| Testing | xUnit |
| CI/CD | GitHub Actions |
| Cloud | Azure App Service |

## Project Structure

```
src/
  EventManagement.Domain          Entities, enums and business rules
  EventManagement.Application     Services, DTOs, repository interfaces
  EventManagement.Infrastructure  EF Core, repositories, Identity, JWT
  EventManagement.Api             Controllers, middleware, SPA (wwwroot)
tests/
  EventManagement.Tests           Unit and persistence tests
.github/workflows/                CI and deployment pipelines
```

Dependencies point inward: `Api -> Application -> Domain`, and `Infrastructure -> Application`.

## How to Run Locally

**Prerequisite:** [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```bash
git clone https://github.com/UjasBanke/event-management-WIPRO.git
cd event-management-WIPRO
dotnet run --project src/EventManagement.Api
```

Open **http://localhost:5080** in a browser. API documentation is available at **http://localhost:5080/swagger**.

In development mode the application creates a local SQLite database and loads demo data and demo users automatically.
You can also register a new account (new accounts are Participants). A Super Admin can promote users to Organiser.

### Run the tests

```bash
dotnet test
```

## Key Design Decisions

- **Capacity control** – a user cannot book the same event twice (unique constraint). When an event is full, new bookings are placed on a waitlist; cancelling a confirmed booking promotes the first person on the waitlist.
- **Concurrency safety** – events carry a version token, so two people booking the last seat at the same time cannot overbook the event.
- **Security** – passwords are hashed by ASP.NET Identity, accounts lock after repeated failed logins, endpoints are protected with role-based authorization, and ownership rules stop an Organiser from editing another Organiser's events.
- **No secrets in source control** – all sensitive settings are supplied through environment variables or Azure App Settings.

## CI/CD

- **CI workflow** (`ci.yml`) – on every push and pull request: restore packages, build in Release, run unit tests, upload test results and coverage, publish the build artifact. The workflow fails if any test fails.
- **Deployment workflow** (`deploy-azure.yml`) – builds, tests and deploys the application to Azure App Service, then checks the `/health` endpoint.

## API Overview

| Area | Endpoints |
|---|---|
| Auth | `POST /api/auth/register`, `login`, `forgot-password`, `reset-password`; `GET/PUT /api/auth/me`; `POST /api/auth/change-password` |
| Events | `GET /api/events`, `GET /api/events/{id}`, `POST /api/events`, `PUT /api/events/{id}`, `DELETE /api/events/{id}`, `POST /api/events/{id}/publish`, `cancel`, `book`, `GET /api/events/{id}/participants` |
| Bookings | `GET /api/bookings/mine`, `DELETE /api/bookings/{id}`, `POST /api/bookings/{id}/attendance` |
| Reports | `GET /api/reports/dashboard`, `GET /api/reports/events/{id}/attendance` (and `.csv`) |
| Users | `GET/POST /api/users`, `PUT /api/users/{id}/role`, `PUT /api/users/{id}/active` |
| Notifications | `GET /api/notifications`, `POST /api/notifications/{id}/read` |
| Health | `GET /health` |


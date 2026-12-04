# Architecture notes

## Layers (Clean Architecture)

```
Api ──► Application ──► Domain
 └────► Infrastructure ──► Application
```

* **Domain** – `Event` owns its invariants (valid dates/capacity, publish/cancel transitions, "is open for booking"). Throws `DomainException`.
* **Application** – use-case services (`EventService`, `BookingService`, `ReportService`, `NotificationService`) talk to
  repository interfaces and `IUnitOfWork`, so they are unit-tested with in-memory fakes. `SeatAllocator` holds the seat/waitlist logic in one place.
* **Infrastructure** – EF Core (`AppDbContext`), repositories, Unit of Work, ASP.NET Identity, JWT issuing, DB seeding. Swappable SQLite ↔ SQL Server via config.
* **Api** – thin controllers, `[Authorize(Roles=…)]`, RFC 7807 error middleware, security headers, Swagger, `/health`, static SPA.

## Authentication & authorization

1. `POST /api/auth/login` validates credentials with Identity (lockout enabled) and returns a signed **JWT** (HS256, 60 min) with `sub`, `name`, `role` claims.
2. The SPA sends `Authorization: Bearer <token>`. Tokens are validated for issuer, audience, signature and lifetime.
3. Authorization is **role-based at the controller** (who may call it) and **ownership-based in the service layer** (an Organiser may only touch their own events; SuperAdmin may touch all).
4. Self-registration always yields **Participant**; only a SuperAdmin can promote users. Deactivated users cannot sign in.

## Booking & capacity rules

* Unique index `(EventId, UserId)` – a user can never hold two bookings for one event (re-booking after cancelling reuses the row).
* Booking is allowed only for Published events that have not started.
* If confirmed seats < capacity → **Confirmed**, else → **Waitlisted** (FIFO position shown).
* Cancelling a confirmed booking **promotes the first waitlisted user** and notifies them; raising capacity does the same.
* **Concurrency:** `Event.Version` is an EF concurrency token. Two people grabbing the last seat at the same instant → one save fails,
  the service retries (`ConcurrencyRetry`), re-reads the count and the second person is waitlisted. Overbooking cannot happen.

## Key decisions

| Decision | Reason |
|---|---|
| SPA served from the API's `wwwroot` | One deployable → one free App Service, no CORS in production. |
| Vanilla JS SPA (no build step) | Zero toolchain, CI only needs the .NET SDK; all text rendered via `textContent` (XSS-safe). |
| SQLite for dev, SQL Server for prod | Run anywhere with no setup; Azure SQL via a single setting. |
| Repository + Unit of Work | Required by the brief; keeps services testable. |
| Secrets only via environment/App Settings | App refuses to start without a strong `Jwt__Key`; no default prod credentials. |
| Notifications in-app (+ `IEmailSender` abstraction) | Delivered without an SMTP dependency; `LoggingEmailSender` can be swapped for SendGrid/ACS. |

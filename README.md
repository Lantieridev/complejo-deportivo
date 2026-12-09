<p align="center">
  <img src="docs/images/cover.png" alt="Complejo Deportivo: a court seen from above with a booking highlighted" width="100%">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-ffa23a?style=flat-square&labelColor=0b1f14&logo=dotnet&logoColor=white" alt=".NET 10">
  <img src="https://img.shields.io/badge/EF_Core-10.0-2f6a4a?style=flat-square&labelColor=0b1f14" alt="EF Core 10">
  <img src="https://img.shields.io/badge/Auth-JWT-a5c4b1?style=flat-square&labelColor=0b1f14" alt="JWT auth">
  <img src="https://img.shields.io/badge/Tests-521_passing-ffa23a?style=flat-square&labelColor=0b1f14" alt="521 tests passing">
  <img src="https://img.shields.io/badge/Coverage-100%25_branch-2f6a4a?style=flat-square&labelColor=0b1f14" alt="100% branch coverage">
  <img src="https://img.shields.io/github/actions/workflow/status/Lantieridev/complejo-deportivo/ci.yml?branch=main&style=flat-square&labelColor=0b1f14&label=CI" alt="CI status">
  <img src="https://img.shields.io/badge/License-MIT-a5c4b1?style=flat-square&labelColor=0b1f14" alt="MIT license">
</p>

<p align="center">
  <a href="#screenshots">Screenshots</a> ·
  <a href="#architecture">Architecture</a> ·
  <a href="#features">Features</a> ·
  <a href="#setup">Setup</a> ·
  <a href="#testing">Testing</a>
</p>

---

A booking system for sports facility complexes: courts, availability, multi-court reservations with time-based pricing, and a role-based admin dashboard. Built with **Clean Architecture** (ASP.NET Core 10 + EF Core), fully covered by an integration-first test suite running against a real SQL Server via Testcontainers, with a static HTML/JS frontend consuming the API.

---

## Screenshots

<p align="center">
  <img src="docs/images/login.jpg" alt="Login and sign-up with the court brand panel" width="49%">
  <img src="docs/images/complejos.jpg" alt="The two complexes with their courts and amenities" width="49%">
</p>
<p align="center">
  <img src="docs/images/reservar.jpg" alt="Booking page with filters, time slots and the Tu turno summary" width="70%">
</p>

## Architecture

Four class libraries with compiler-enforced, one-directional dependencies — `Domain` has zero references to EF Core or any framework concern:

```mermaid
flowchart LR
    Api["ComplejoDeportivo.Api<br/>Controllers, JWT auth, DI wiring"] --> Application
    Application["ComplejoDeportivo.Application<br/>Services, DTOs, repository interfaces"] --> Domain
    Infrastructure["ComplejoDeportivo.Infrastructure<br/>EF Core, repository implementations"] --> Application
    Infrastructure --> Domain
    Api --> Infrastructure
    Domain["ComplejoDeportivo.Domain<br/>Entities, exceptions — no framework refs"]
```

| Project | Responsibility |
|---|---|
| `ComplejoDeportivo.Domain` | Entities and domain exceptions. No dependency on EF Core, ASP.NET Core, or anything outside the BCL. |
| `ComplejoDeportivo.Application` | Business logic (`Services`), DTOs, repository *interfaces*. Depends only on `Domain`. |
| `ComplejoDeportivo.Infrastructure` | EF Core `DbContext` and repository *implementations*. Depends on `Application` (for the interfaces) and `Domain`. |
| `ComplejoDeportivo.Api` | Controllers, JWT middleware, global exception handling, DI container wiring. The only project that knows about all the others. |
| `ComplejoDeportivo.Tests` | 521 tests: unit tests (services, DTOs, controller edge cases with mocked dependencies) + integration tests against a real SQL Server via Testcontainers, including a full end-to-end reservation flow. |

## Features

- **Multi-court booking** — reserve several courts in a single transaction, hour-by-hour availability checks per court, differential pricing (e.g. floodlit hours after 19:00).
- **Role-based access** — `Cliente` / `Empleado` / `Admin`, enforced per endpoint and per record (a client can only see/cancel their own reservations, validated against their JWT).
- **JWT authentication** with BCrypt password hashing.
- **Availability grid** — a per-complex, per-day grid of 1-hour blocks showing which courts are free, reserved or blocked.
- **No-show tracking** — staff mark a reservation as `Ausente`; three absences block the client from booking for 7 days.
- **Prepayment** — a `PendientePago` state with an expiry (`ExpiraEn`) and a payment-confirmation endpoint that turns the reservation into `Confirmada`.
- **Waitlist** — clients subscribe to a court/time slot and are flagged as notified when a matching reservation is cancelled.
- **Recurring bookings (turnos fijos)** — a weekly series between two dates; cancelling the series cancels its future confirmed reservations.
- **Weekday pricing** — tariffs can target a day of the week (`DiaSemana`) and take precedence over the generic tariff.
- **Split payments and public matches** — participants with an assigned amount per reservation, a pending-balance query, and public reservations other clients can join while spots remain.
- **Admin dashboard** — revenue KPIs, reservation status breakdown, top-10 courts by bookings, top-10 clients by spend, filterable by date range and complex.
- **Full ABMC (CRUD)** for complexes, courts, clients, employees, and user accounts. Court types only expose create/read (no update or delete endpoint exists).

## Tech Stack

- **ASP.NET Core 10** Web API, split into a 4-project Clean Architecture solution
- **Entity Framework Core 10** (SQL Server)
- **JWT Bearer** authentication, **BCrypt.Net** for password hashing
- **Swashbuckle / Swagger** for API exploration
- **xUnit + FluentAssertions + Moq + Testcontainers.MsSql** for testing, **coverlet** for coverage enforcement (100% branch, 99%+ line — see the `Threshold` comment in `ComplejoDeportivo.Tests.csproj` for the one accepted, evidence-backed line exception)

## API Overview

See [endpoints.md](endpoints.md) for the full endpoint reference (permissions, request bodies, and behavior notes per endpoint). Highlights:

| Module | Endpoints |
|---|---|
| Auth | `POST /api/auth/login`, `POST /api/account/register`, `POST /api/account/register-empleado` |
| Reservations | `GET /api/reserva/complejos`, `GET /api/reserva/disponibilidad`, `GET /api/reserva/disponibilidad/grilla`, `POST /api/reserva`, `PUT /api/reserva/cancelar` |
| Reservation extras | `PUT /api/reserva/{id}/ausente`, `POST /api/reserva/{id}/confirmar-pago`, `POST /api/reserva/lista-espera`, `POST /api/reserva/recurrente`, `POST /api/reserva/{id}/participantes`, `GET /api/reserva/publicas`, `POST /api/reserva/{id}/unirse` |
| Dashboard | `GET /api/dashboard` (KPIs, charts, rankings) |
| Admin (ABMC) | Clients, employees, courts, court types, complexes, user accounts |

## Setup

```powershell
# 1. Restore and create the database
dotnet restore
dotnet ef database update --project ComplejoDeportivo.Infrastructure --startup-project ComplejoDeportivo.Api
# or run database/create-database.sql directly against your SQL Server instance

# 2. Set your own JWT signing key (don't use the placeholder in appsettings.json)
dotnet user-secrets set "Jwt:Key" "<your-own-random-secret>" --project ComplejoDeportivo.Api

# 3. Run the API
dotnet run --project ComplejoDeportivo.Api
```

### Database migrations

`database/create-database.sql` creates the base schema. Incremental changes live in `database/migrations/` as idempotent SQL scripts, applied in filename order:

| Script | Change |
|---|---|
| `001_add_no_show_ausente_and_cliente_penalizacion.sql` | `Ausente` state, `Cliente.CantidadAusencias` and `Cliente.BloqueadoHasta` |
| `002_add_tarifa_dia_semana.sql` | `Tarifa.DiaSemana` |
| `003_add_lista_espera.sql` | `ListaEspera` table |
| `004_add_pendiente_pago_and_expiracion.sql` | `PendientePago` state and `Reserva.ExpiraEn` |
| `005_add_reserva_recurrente.sql` | `ReservaRecurrente` table and `Reserva.ReservaRecurrenteId` |
| `006_add_participante_reserva_and_publica.sql` | `ParticipanteReserva` table and the public-reservation columns on `Reserva` |

The test suite applies them automatically to its disposable container. They are **not** applied to any real database automatically: run them manually, in order, with the owner's approval.

The frontend (`Front/`) is static HTML/JS — open `Front/index.html` directly or serve it from any static file server, pointed at the running API.

## Testing

```powershell
dotnet test
```

Runs unit tests plus full integration tests against a real, disposable SQL Server instance spun up via [Testcontainers](https://testcontainers.com/) — requires Docker running locally. Enforces a coverage threshold (`coverlet.msbuild`) on every run; a coverage regression fails the build, same as CI.

## Academic Context

Developed as the final integrative assignment (TPI) for Programación II at UTN FRC — object-oriented design, layered architecture, a Web API consumed by a web client, and JWT-based auth were the core requirements. Since then, refactored into a proper Clean Architecture split and brought to a fully-tested state for portfolio presentation.

---

*Developed by [Martin Lantieri](https://github.com/Lantieridev) - 2026*

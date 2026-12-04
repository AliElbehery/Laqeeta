# Laqeeta — Metro Lost & Found

Laqeeta is a lost-and-found management application for metro stations. Passengers can submit reports for belongings they have lost and follow possible matches. Station employees register found items, review suggested matches, verify ownership claims, and hand items back. Administrators manage employee accounts and view operational totals.

The repository currently contains an ASP.NET Core MVC website and a REST API in the same ASP.NET Core application.

## Contents

- [What the application currently does](#what-the-application-currently-does)
- [Technology](#technology)
- [Solution structure](#solution-structure)
- [Architecture and responsibilities](#architecture-and-responsibilities)
- [Domain model](#domain-model)
- [Authentication and authorization](#authentication-and-authorization)
- [API endpoints](#api-endpoints)
- [MVC pages](#mvc-pages)
- [Localization and time handling](#localization-and-time-handling)
- [Requirements](#requirements)
- [Configuration](#configuration)
- [Run locally](#run-locally)
- [Database and migrations](#database-and-migrations)
- [Development seed data](#development-seed-data)
- [Tests](#tests)
- [Current implementation notes](#current-implementation-notes)

## What the application currently does

### Passenger

- Register a passenger account and sign in.
- Create, list, view, and cancel personal lost-item reports.
- Browse possible matches generated for personal reports.
- Submit an ownership claim after an employee confirms a match.
- View personal notifications, filter unread notifications, and mark notifications as read.
- View account details and change the account password.

### Station employee

- View a dashboard for the employee's assigned station.
- Register found items and record private identifying details for later ownership verification.
- List items currently held at the assigned station and filter them by status.
- View item details and transfer an item to another station that accepts items.
- Review suggested matches for items held at the assigned station, then confirm or reject suggestions.
- Review claims associated with items at the assigned station.
- Record identity-document and secret-answer checks, approve or reject a claim, and hand over a verified item.

Employee operations are scoped to the station assigned to the signed-in employee.

### Administrator

- View dashboard totals for employees, passengers, stations, lost reports, found items, claims, and suggested matches.
- Search employee records by name, username, email, or station name.
- Move through the employee list using cursor-based previous/next navigation.
- Activate or deactivate employee accounts (an administrator cannot deactivate their own account through this action).
- Create employee accounts and assign each employee to a station.

### Matching and notifications

- A lost report is checked against found items when the report is created.
- A newly registered found item is checked against existing lost reports.
- The current matching rules compare category, color, metro-line membership, and the relationship between the lost date and found date. Only eligible reports and items are considered; closed reports and items no longer in storage are excluded.
- A unique database index prevents the same report/item pair from being recorded more than once. The matching service retries once after a duplicate-pair race.
- Passengers receive notifications about possible matches and relevant claim/return updates.
- Private identifying details recorded for a found item are included in staff responses, not passenger match responses.

## Technology

| Area | Technology used in this repository |
|---|---|
| Language | C# |
| Runtime / framework | .NET 10, ASP.NET Core |
| Web UI | ASP.NET Core MVC, Razor Views |
| API | ASP.NET Core Web API |
| Persistence | Entity Framework Core 10 |
| Main database provider | SQL Server |
| Test database provider | SQLite in-memory |
| Authentication | JWT bearer tokens for API requests; cookies for MVC pages |
| API documentation | Swagger / Swashbuckle (Development environment) |
| Tests | xUnit |

## Solution structure

The solution file is `Laqeeta.slnx` and currently contains these projects:

```text
Laqeeta.slnx
├── Laqeeta/                         # ASP.NET Core host: API + MVC website
│   ├── Auth/                        # JWT options, token and session validation
│   ├── Controllers/                 # REST API controllers
│   ├── Mapping/                     # Domain models -> API response DTOs
│   ├── Middleware/                 # API exception handling
│   ├── Views/                       # Razor pages
│   ├── Web/Controllers/             # MVC controllers
│   ├── Web/Models/                  # MVC view models
│   ├── wwwroot/css/                 # Website styles
│   ├── Program.cs                   # Dependency registration and HTTP pipeline
│   └── appsettings*.json            # Application configuration
│
├── Laqeeta.Application/             # Application services / use cases
│   ├── Abstractions/                # Repository contracts used by services
│   └── Services/                    # Auth, admin, report, item, match, claim,
│                                    # notification and station services
│
├── Laqeeta.Infrastructure/          # Persistence implementation
│   ├── Data/                        # AppDbContext, EF configurations, migrations,
│   │                                # database seeding and DB error helpers
│   └── Repositories/                # EF Core repository implementations
│
├── laqeeta.Core/                    # Domain models and shared contracts
│   ├── DTOs/
│   ├── Enums/
│   ├── Exceptions/
│   ├── Interfaces/
│   ├── Localization/
│   ├── Models/
│   └── Time/
│
└── Laqeeta.Tests/                   # xUnit tests and SQLite test scenario
```

## Architecture and responsibilities

The current project references are:

```text
Laqeeta (ASP.NET Core host)
  ├── Laqeeta.Application ──> laqeeta.Core
  └── Laqeeta.Infrastructure ──> Laqeeta.Application
                                  └──> laqeeta.Core

Laqeeta.Tests references the projects it tests.
```

- **Core** contains domain entities, enums, DTOs, service interfaces, domain exceptions, localization messages, and Egypt-time helpers. It does not reference Infrastructure.
- **Application** contains the application services and the repository abstractions those services use.
- **Infrastructure** contains Entity Framework Core, SQL Server configuration, migrations, database seeding, and repository implementations.
- **Laqeeta** is the composition root. `Program.cs` registers the Application and Infrastructure layers, configures authentication and authorization, and hosts both API and MVC endpoints.

Dependency registration is split between `AddApplication()` and `AddInfrastructure(connectionString)`.

The MVC controllers use application service interfaces for the main workflows. This description reflects the current source tree; it does not imply that every possible architectural concern or deployment concern has been implemented.

## Domain model

| Entity | Responsibility |
|---|---|
| `User` | Passenger, employee, or administrator account |
| `MetroLine` | Metro line |
| `Station` | Metro station and whether it accepts found items |
| `StationLine` | Join entity connecting stations and metro lines (many-to-many) |
| `LostReport` | Passenger's report describing a lost item |
| `FoundItem` | Item registered by station staff, including its found-at and current stations |
| `PossibleMatch` | Suggested relationship between a lost report and a found item |
| `OwnershipClaim` | Passenger's claim for a confirmed match and the staff verification/handover record |
| `Notification` | Notification belonging to a user, optionally associated with a report or match |

The report, found-item, match, and claim statuses are separate enums. A claim is associated with a possible match through a unique `MatchId`, so a match can have at most one claim.

The EF Core model configures foreign keys, delete behaviors, unique indexes for usernames/emails and match pairs, and supporting indexes for selected status/filter queries.

## Authentication and authorization

The application selects its authentication mechanism based on the request path:

- Requests under `/api` use JWT bearer authentication.
- Browser MVC pages use cookie authentication.

The configured authorization policies are:

| Policy | Required role |
|---|---|
| `PassengerOnly` | `User` |
| `EmployeeOnly` | `Employee` |
| `AdminOnly` | `Admin` |

Passenger self-registration always creates a `User` account. Employee accounts are created through an administrator-protected operation and are assigned to a station.

The JWT includes the user ID, username, role, security stamp, and (when assigned) station ID. Cookie and JWT-authenticated requests validate the account's active state, role, and security stamp against the database. Changing a password updates the security stamp, invalidating previously issued sessions.

Login and registration are protected by a rate-limit policy configured for 10 requests per minute per client IP address.

## API endpoints

All API routes are prefixed with `/api`. The following table lists the routes declared by the current API controllers.

| Method | Endpoint | Access | Purpose |
|---|---|---|---|
| POST | `/api/auth/register` | Anonymous | Register a passenger |
| POST | `/api/auth/login` | Anonymous | Sign in and receive a JWT |
| GET | `/api/auth/me` | Authenticated | Get the current user's profile |
| POST | `/api/auth/change-password` | Authenticated | Change the current user's password |
| POST | `/api/auth/employees` | Admin | Create an employee account |
| GET | `/api/stations/lines` | Public | List metro lines |
| GET | `/api/stations` | Public | List stations; optional `lineId` and `acceptsItems` filters |
| POST | `/api/lost-reports` | Passenger | Create a lost report |
| GET | `/api/lost-reports` | Passenger | Get the current passenger's reports (cursor pagination) |
| GET | `/api/lost-reports/{id}` | Passenger | Get one of the current passenger's reports |
| POST | `/api/lost-reports/{id}/cancel` | Passenger | Cancel a report |
| GET | `/api/lost-reports/{id}/matches` | Passenger | Get matches for a personal report |
| POST | `/api/found-items` | Employee | Register a found item |
| GET | `/api/found-items` | Employee | List items at the employee's station; optional status filter |
| GET | `/api/found-items/{id}` | Employee | Get an item held at the employee's station |
| POST | `/api/found-items/{id}/transfer` | Employee | Transfer an eligible item |
| GET | `/api/matches` | Employee | List matches for the employee's station; optional status filter |
| POST | `/api/matches/{id}/confirm` | Employee | Confirm a suggested match |
| POST | `/api/matches/{id}/reject` | Employee | Reject a suggested match |
| POST | `/api/claims` | Passenger | Submit a claim for a confirmed match |
| GET | `/api/claims/mine` | Passenger | List the current passenger's claims |
| GET | `/api/claims` | Employee | List claims for the employee's station; optional status filter |
| POST | `/api/claims/{id}/verify` | Employee | Approve or reject a claim after verification checks |
| POST | `/api/claims/{id}/hand-over` | Employee | Hand over a verified item |
| GET | `/api/notifications` | Authenticated | List own notifications; optional `unreadOnly` filter |
| POST | `/api/notifications/{id}/read` | Authenticated | Mark one notification as read |
| POST | `/api/notifications/read-all` | Authenticated | Mark all own notifications as read |

For authenticated API requests, send the token in the standard header:

```http
Authorization: Bearer <token>
```

The API controllers return DTOs rather than exposing EF Core entities directly. Domain errors are mapped by `ExceptionHandlingMiddleware` to HTTP responses (including 400, 401, 403, 404, and 409). In Development, unexpected API errors include diagnostic exception details; production responses use a generic message.

Swagger UI is registered in the Development environment.

## MVC pages

The MVC website is hosted by the same application.

| Area | Route examples | Purpose |
|---|---|---|
| Home | `/` | Home page |
| Account | `/account/login`, `/account/register`, `/account/profile`, `/account/logout` (logout is POST) | Sign in, register, profile/password, sign out |
| Passenger | `/reports`, `/reports/new`, `/reports/{id}` | List, create, view, cancel reports and submit claims |
| Notifications | `/notifications`, `/notifications/{id}/read`, `/notifications/read-all` | View and manage notifications |
| Employee dashboard | `/staff` | Station-specific summary |
| Found items | `/staff/items`, `/staff/items/new`, `/staff/items/{id}` | List, register, inspect, and transfer found items |
| Employee match/claim review | API endpoints under `/api/matches` and `/api/claims` | Match and claim review endpoints are provided by the API |
| Administrator | `/admin`, `/admin/employees` | Dashboard and employee management |
| Employee creation | `/staff/employees/new` | Admin-only employee creation form |

MVC pages use cookie authentication. The route and authorization attributes on the controllers are the source of truth for access restrictions.

## Localization and time handling

- Localization messages are defined in `laqeeta.Core/Localization`.
- API notification responses and domain-error responses use the request's `Accept-Language` header. Arabic is selected with `Accept-Language: ar`; English is the default.
- Notification rows with a known notification code are translated at response time. Older rows without a code retain their stored title and message.
- Egypt time-zone conversion helpers are defined in `laqeeta.Core/Time`. Lost-date validation and found-item form input use Egypt-local time rules; found timestamps are stored as UTC `DateTimeOffset` values.

## Requirements

- .NET 10 SDK
- SQL Server (the checked-in configuration uses SQL Server Express)
- EF Core CLI tool for manual migration commands

Install the EF Core CLI tool if needed:

```bash
dotnet tool install --global dotnet-ef
```

## Configuration

### Connection string

The application reads `ConnectionStrings:DefaultConnection`. The checked-in `Laqeeta/appsettings.json` contains a local SQL Server Express connection string. Change it for your SQL Server instance or override it with user-secrets/environment variables.

### JWT signing key

A JWT signing key is required. Startup fails if `Jwt:Key` is empty or shorter than 32 characters.

For local development, configure it with User Secrets from the repository root:

```bash
dotnet user-secrets set "Jwt:Key" "<your-private-random-key-of-at-least-32-characters>" --project Laqeeta
```

You can also use the environment variable `Jwt__Key`. Do not use the development key from `appsettings.Development.json` outside local development, and do not commit production secrets.

### First administrator

In Development, the seeder can create the first administrator when all of these settings are supplied:

- `AdminSeed:Username`
- `AdminSeed:Email`
- `AdminSeed:Password`
- `AdminSeed:FullName`
- `AdminSeed:Phone`

Example User Secrets commands (replace the sample values):

```bash
dotnet user-secrets set "AdminSeed:Username" "<admin-username>" --project Laqeeta
dotnet user-secrets set "AdminSeed:Email" "<admin-email>" --project Laqeeta
dotnet user-secrets set "AdminSeed:Password" "<private-password>" --project Laqeeta
dotnet user-secrets set "AdminSeed:FullName" "<admin-full-name>" --project Laqeeta
dotnet user-secrets set "AdminSeed:Phone" "<admin-phone>" --project Laqeeta
```

The configured administrator password must be at least 8 characters and contain at least one letter and one digit. If an administrator already exists, the seeder does not create another one.

## Run locally

From the repository root:

```bash
dotnet restore Laqeeta.slnx
dotnet build Laqeeta.slnx
dotnet run --project Laqeeta
```

The checked-in launch profiles configure these local addresses:

- HTTP: `http://localhost:5270`
- HTTPS: `https://localhost:7024`

The launch profiles set the environment to Development. Swagger, automatic migration, and development seeding are enabled only in Development by the current startup code.

## Database and migrations

The EF Core context is `Laqeeta.Infrastructure.Data.AppDbContext`. Entity configurations are in `Laqeeta.Infrastructure/Data/Configurations`, and migrations are in `Laqeeta.Infrastructure/Data/Migrations`.

In Development, application startup runs:

1. `Database.MigrateAsync()`
2. `DbSeeder.SeedAsync()`
3. `DbSeeder.SeedAdminAsync()`

Outside Development, this startup code does not automatically apply migrations or seed data. Apply migrations as part of the deployment process, for example:

```bash
dotnet ef database update --project Laqeeta.Infrastructure --startup-project Laqeeta
```

## Development seed data

The Development seeder inserts sample metro lines, stations, passenger/employee accounts, and a sample lost-report/found-item/match/notification flow when the relevant tables are empty.

The sample passenger and employee accounts use the development-only password `Passw0rd!`. Current seeded usernames include:

- Passenger: `omar`
- Passenger: `sara`
- Employee: `emp.sadat`
- Employee: `emp.attaba`

These are local demonstration accounts, not production credentials. The seeder does not create an administrator with a hard-coded password; administrator creation requires the explicit `AdminSeed` settings described above.

## Tests

Run the test suite with:

```bash
dotnet test Laqeeta.slnx
```

The `Laqeeta.Tests` project uses xUnit and an in-memory SQLite database. Its shared test scenario creates a fresh SQLite-backed application context and sample metro/users for each test scenario. The test source covers application services and selected MVC behavior, including authentication, reports, found items, matching, claims, notifications, stations, admin operations, localization, concurrency, and end-to-end workflows.

SQLite is used for automated tests; it is not the production database provider configured by the application. A successful SQLite test run does not replace verification against SQL Server.

## Current implementation notes

- The station-list API currently returns the full filtered station list; it does not implement pagination.
- Lost-report listing and the administrator employee list use cursor-based pagination with a page size of 10.
- The application is configured for SQL Server in the Infrastructure layer. SQLite is configured in the test project only.
- Automatic migration and sample seeding are Development-only behaviors in the current `Program.cs`.
- This README documents the checked-in implementation. It does not claim that deployment automation, Docker configuration, CI/CD, or production hosting setup is included in this repository.

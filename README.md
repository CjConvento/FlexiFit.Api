# FlexiFit API

FlexiFit API is the backend REST API for the FlexiFit mobile and admin applications. It provides authentication, onboarding and profile management, nutrition planning and tracking, workout programming and completion, calendar history, progress tracking, notifications, and administrative endpoints.

The API is built with ASP.NET Core 8 and uses PostgreSQL as its relational database. Business logic is organized in service classes and exposed through controller endpoints; EF Core is the primary ORM, with Dapper used for selected SQL queries.

## Technology

- .NET 8 / ASP.NET Core Web API
- Entity Framework Core 8 with Npgsql and PostgreSQL
- Dapper for selected direct SQL queries
- JWT bearer authentication and Firebase Admin SDK integration
- Appwrite Storage integration for file uploads
- Swagger UI / OpenAPI through Swashbuckle
- Dockerfile and GitHub Actions deployment workflow

## Repository layout

```text
FlexiFit.Api/
├── Controllers/       # HTTP endpoints
├── Dtos/              # API request and response models
├── Entities/          # EF Core entities and database context
├── Extensions/        # Dependency registration, auth, and pipeline setup
├── Helpers/           # Shared utility helpers
├── Mappers/           # DTO mapping
├── Middleware/        # API exception handling
├── Migrations/        # EF Core database migrations
├── Services/          # Business logic and integrations
└── wwwroot/           # Swagger UI and static assets

.github/workflows/     # CI/CD workflow
Dockerfile             # .NET 8 container build
FlexiFit.Api.sln       # Solution
```

### Main API areas

| Route prefix | Responsibility |
|---|---|
| `/api/auth` | Registration, login, and token refresh |
| `/api/mobile` | Mobile bootstrap, dashboard, and onboarding |
| `/api/profile` | Profile, status, avatar, and weight |
| `/api/nutrition` | Daily nutrition, meal items, water, and completion |
| `/api/workout` | Workout sessions, completion, skip eligibility, and history |
| `/api/calendar` | Schedule, day/week views, and progress |
| `/api/progress` | Progress statistics |
| `/api/notifications` | Notification settings and history |
| `/api/settings/account` | Account updates, export, reset, and termination |
| `/api/admin` | Administrative operations |

Use Swagger for the complete endpoint list and request/response schemas.

## Core behavior

- JWT bearer authentication protects authenticated API operations. Firebase Admin SDK integration is used for Firebase identity verification.
- Nutrition and workout planning are handled by dedicated services, with user-specific data stored in relational tables.
- Nutrition templates, meal logs, food allergies, calorie targets, and completion status are managed separately from workout progression.
- EF Core mappings and migrations are in `FlexiFit.Api/Entities` and `FlexiFit.Api/Migrations`.
- Appwrite Storage is the configured blob-storage implementation. An Azure Blob service implementation is also present in the codebase but is not the registered default.

## Requirements

- .NET 8 SDK
- PostgreSQL database
- Firebase project credentials for Firebase-backed authentication flows
- Appwrite project and storage API key for file-storage operations

## Local setup

Clone the repository and move into its root:

```bash
git clone https://github.com/CjConvento/FlexiFit.Api.git
cd FlexiFit.Api
```

Configure the API using .NET configuration. You can use user secrets or environment variables rather than committing credentials. The connection string key is `ConnectionStrings:FlexifitDb`; JWT settings are under `Jwt`; Appwrite settings are under `StorageSettings:Appwrite`.

Example environment variable names:

```text
ConnectionStrings__FlexifitDb
Jwt__Key
Jwt__Issuer
Jwt__Audience
Jwt__ExpiresMinutes
StorageSettings__Appwrite__Endpoint
StorageSettings__Appwrite__ProjectId
StorageSettings__Appwrite__ApiKey
```

Firebase Admin credentials can be supplied as either:

- `FIREBASE_SERVICE_ACCOUNT`, containing the service-account JSON (plain JSON or Base64), or
- a service-account file at `Credentials/firebase-service-account.json` for local development. The deployed configuration also checks `/etc/secrets/firebase-service-account.json`.

The project includes `FlexiFit.Api/appsettings.template.json` as a configuration reference. Replace all placeholders with values for your own environment; do not commit secrets.

Restore, build, and run from the repository root:

```bash
dotnet restore FlexiFit.Api/FlexiFit.Api.csproj
dotnet build FlexiFit.Api/FlexiFit.Api.csproj
dotnet run --project FlexiFit.Api/FlexiFit.Api.csproj
```

With the included `http` launch profile, open Swagger at [http://localhost:5160/swagger](http://localhost:5160/swagger). The URL can vary if you use a different launch profile or hosting configuration.

The API checks database connectivity during startup. Apply the repository's EF Core migrations to the configured database when needed:

```bash
dotnet ef database update --project FlexiFit.Api/FlexiFit.Api.csproj
```

## Docker

Build the container from the repository root:

```bash
docker build -t flexifit-api .
```

Run it with the required configuration supplied through environment variables. For example:

```bash
docker run --rm -p 8080:80 \
  -e ConnectionStrings__FlexifitDb="Host=...;Database=...;Username=...;Password=..." \
  -e Jwt__Key="replace-with-a-secret-of-at-least-32-characters" \
  -e Jwt__Issuer="your-issuer" \
  -e Jwt__Audience="your-audience" \
  flexifit-api
```

Configure Firebase and Appwrite credentials as needed for the features you use.

## Deployment

The repository includes:

- `Dockerfile` for building a .NET 8 container image.
- `.github/workflows/deploy.yml`, which publishes the API and deploys to AlwaysData on pushes to `master`. The workflow requires the `ALWAYSDATA_SSH_PASSWORD` GitHub Actions secret.

The deployment workflow and Dockerfile are separate deployment options. Configure database, JWT, Firebase, and Appwrite settings in the target environment; do not store production credentials in the repository.

## Related project

- [FlexiFit Android app](https://github.com/CjConvento/FlexiFitApp_Initial)

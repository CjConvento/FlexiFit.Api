# FlexiFit API — Personalized Fitness & Nutrition Planning Platform Core

**Status: Active development (staging).** — Authentication, the relational schema, the calculation engines and the Swagger documentation layer are working on a staging deployment. Automated tests do not exist yet, and a structured refactor is in progress. See the [Roadmap](#engineering--scaling-roadmap) and the per-feature status tags below.

A **REST Web API** engineered to power the entire FlexiFit personalized fitness ecosystem following enterprise architectural patterns. The backend uses a deterministic, rule-based algorithm to compute calorie and macro targets, seed a 28-day meal plan, and generate progressive workout programs. It includes rehab-aware program selection for users with injuries.

> **Project history:** FlexiFit began as my BSIT capstone project. I am continuing it as a portfolio project: hardening the backend, cleaning up the architecture, and documenting what is shipped and what is planned. It uses a layered, service-oriented design (controllers → services → EF Core), DTOs, dependency injection, global exception handling and CI/CD. It is not a finished production system, and known weak spots are listed openly in the roadmap

**Performance note:** co-locating the API host (AlwaysData) and the Supabase PostgreSQL region cut onboarding latency from about 10s to about 2.5s. Further gains are planned (see Roadmap)

---

## Technology Stack & Core Infrastructure

| Layer | Technologies |
|---|---|
| **Backend** | C# / .NET 8 (ASP.NET Core Web API) |
| **Data access** | Entity Framework Core 8 (Npgsql) for almost all queries. **Dapper** is used only for raw SQL in admin and user-management code (`AdminService`, `UserService`) |
| **Database** | PostgreSQL on Supabase (38 tables) |
| **Authentication** | JWT Bearer tokens, Firebase Admin SDK (token verification), BCrypt (password hashing) |
| **Object storage** | Appwrite Storage (workouts, foods, avatars buckets) |
| **API docs** | Swagger UI (Swashbuckle) |
| **Hosting** | AlwaysData, deployed by GitHub Actions |
| **Version control** | Git and GitHub Actions |

---

## Database Architecture

The 38 tables use module prefixes:
 
- **`usr_` (users and identity):** accounts, profiles, device tokens, notification settings and history, onboarding details, and program tracking (`usr_user_program_instances`, `usr_user_session_instances`, `usr_user_workout_sessions`, `usr_user_session_workouts`). `usr_user_profile_versions` stores a snapshot of each onboarding.
- **`ntr_` (nutrition):** food items, allergies, meal templates, per-user cycle targets, nutrition profiles, daily and meal logs, water logs, and the 28-day `ntr_meal_plan_calendar`.
- **`wrk_` and `wkt_` (workouts):** program templates, template days, day-type workout pools, the workout catalog, and workout calendars.
- **Shared:** `act_activity_summary` (calories burned per date) and `daily_progress_log` (one row per completed program day).

---
 
## Core Business Rules
 
1. **28-day cycle.** The day structure (PUSH, PULL, LOWER, rest, …) is defined for week 1 and repeats for weeks 2–4. Main exercises are **shuffled** from the day-type pool on each session (filtered by fitness level and calorie-burn target, no duplicates per session), so repeated days differ. Meal templates rotate through four weekly variations (A–D). Sets/reps/load progression within a cycle is on the roadmap; progression currently happens by fitness level between cycles.
2. **Up to 3 programs** per user. Each has its own current day, while all of them share one meal calendar.
3. **Dates are fixed at onboarding.** Day 1 is the onboarding date and each later day is +1. Progression is tracked by day number, and advancing never rewrites dates.
4. **A day advances only when the workout and nutrition day is `DONE`/`SKIPPED`.** Meeting the calorie goal is a performance indicator only.
5. **Level-up:** a finished non-rehab program moves Beginner → Intermediate → Advanced, and Advanced repeats. Rehab programs stay on the rehab level.
 
---

## Repository layout

```text
FlexiFit.Api/
├── Controllers/       # HTTP endpoints (mobile, workout, nutrition, calendar, admin, auth, ...)
├── Dtos/              # Request and response models
├── Entities/          # EF Core entities and FlexifitDbContext
├── Enums/             # Status enums (string wire format)
├── Extensions/        # Service registration, auth and pipeline setup
├── Helpers/           # Shared utilities
├── Mappers/           # Entity to DTO mapping
├── Middleware/        # GlobalExceptionMiddleware
├── Migrations/        # EF Core migrations
├── Services/          # Business logic and integrations
└── wwwroot/           # Swagger UI and static assets
 
.github/workflows/     # CI/CD (build, deploy, restart, version check)
Dockerfile             # .NET 8 container build
FlexiFit.Api.sln       # Solution
TODO.md                # Working notes for the refactor
```

---

## Engineering & Security Architecture

| Feature | Status | Notes |
|---|---|---|
| **Firebase token verification** | ✅ Shipped | Client tokens are verified server-side with the Firebase Admin SDK and matched against the user table |
| **Role-based access control** | ✅ Shipped | JWT bearer auth with `[Authorize(Roles = "ADMIN")]` on admin controllers. Role checks only, no custom authorization policies |
| **CI/CD pipeline** | ✅ Shipped | GitHub Actions builds, uploads, restarts the AlwaysData site, then calls `/version` to confirm the running commit matches |
| **Global exception handling** | ✅ Shipped | One middleware maps exceptions to JSON responses (400, 401, 404, 409, 500) |
| **Onboarding in one transaction** | ✅ Shipped | Profile, targets, calendar, meals and program sessions are created atomically |
| **Dev-only diagnostics** | ✅ Shipped | Debug endpoints return 404 outside the Development environment |
| **Typed responses for Swagger** | 🟡 Partial | Bootstrap, onboarding, export, admin stats and activity logs are typed. About 16 service methods still return `object`, so Swagger shows no schema for them |
| **Status enums** | 🟡 Partial | `Enums/StatusEnums.cs` defines 8 enums with string JSON output. They are not yet applied to entities, and most code still compares strings such as `"ACTIVE"` |
| **Decimal for nutrition** | ✅ Shipped | Nutrition DTOs, the calculator and the services use `decimal`. Only the meal generator's internal scoring still uses `double` |
| **In-memory caching** | 🗺️ Roadmap | `IMemoryCache` is registered but nothing reads or writes it yet |
| **Automated tests** | 🗺️ Roadmap | There is no test project yet |

---
 
## Local Setup
 
### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- PostgreSQL (or a Supabase project)
- Visual Studio 2022 or VS Code
 
### Install
 
```bash
git clone https://github.com/CjConvento/FlexiFit.Api
cd FlexiFit.Api
```
 
Copy `FlexiFit.Api/appsettings.template.json` to `FlexiFit.Api/appsettings.Development.json` and set:
 
- **Database:** `ConnectionStrings:FlexifitDb`, as an Npgsql connection string. The template shows a SQL Server example, so replace it. With Supabase, use the IPv4 connection pooler.
- **JWT:** `Jwt:Key` (a long random secret), `Jwt:Issuer`, `Jwt:Audience`.
- **Firebase:** set the `FIREBASE_SERVICE_ACCOUNT` environment variable to the service-account JSON (plain or Base64) from Firebase Console → Project Settings → Service Accounts. Keep this file out of Git.
- **Appwrite:** `StorageSettings:Appwrite:Endpoint`, `ProjectId` and `ApiKey`.
- **CORS:** `CorsOrigins` for your front-end origins.
 
### Run
 
```bash
dotnet clean
dotnet run --project FlexiFit.Api/FlexiFit.Api.csproj
```
 
Swagger is available at `/swagger/index.html`.
 
---
 
## Deployment & Hosting
 
Every push to `master` runs `.github/workflows/deploy.yml`:
 
1. Publish the API (.NET 8, framework-dependent).
2. Zip and upload it to AlwaysData over SSH.
3. Restart the site through the AlwaysData API.
4. Poll `/version` until it reports the commit that was just pushed.
 
| Component | URL | Status |
| :--- | :--- | :--- |
| **API (Swagger UI)** | `https://flexifitapi.alwaysdata.net/swagger/index.html` | Live |
| **Admin panel** | `https://flexifitadminpanel.onrender.com` | Live |
| **Database** | Supabase PostgreSQL (IPv4 connection pooler) | 38 tables |
| **Storage** | Appwrite Cloud (`sgp.cloud.appwrite.io`) | 3 buckets |
 
---
 
## Connected Applications
 
| Component | Link | Notes |
| :--- | :--- | :--- |
| **Mobile client** | [FlexiFitApp_Initial](https://github.com/CjConvento/FlexiFitApp_Initial) | Native Android (Kotlin), using JWT bearer sessions against this API |
 
---
 
## Engineering & Scaling Roadmap
 
**Code quality (in progress)**
- [ ] **Split bootstrap and dashboard** out of `MobileService` (over 1,000 lines) into their own services.
- [ ] **Onboarding as an orchestrator.** Break onboarding into step services (profile, targets, program selection, calendar and session seeding) coordinated inside one transaction, so each step can be tested on its own.
- [ ] **Shared user-data wiper** used by both reset and level-up.
- [ ] **Order of work:** write the xUnit tests first (see Testing), then do the onboarding split, so the refactor is protected.
- [ ] **Structured workout progression.** Replace random pool draws with week-by-week sets/reps/load progression (`VariationCode` is fixed to "A" for workouts today).
- [ ] **Finish the enum migration.** Apply the status enums to entities (with value converters) and replace the string comparisons.
- [ ] **Finish typed DTOs.** Replace the remaining `object` returns so Swagger and a generated Kotlin client are accurate.
- [ ] **Level-up archive logic.** Level-up currently deletes the previous cycle's session data. Archive it instead, so users keep their workout history.
- [ ] **Remove leftover one-time tooling,** such as the data-migration controller and the unused Azure blob service.
- [ ] **Translate Taglish comments to English.**
 
**Testing**
- [ ] **Automated tests (`xUnit`).** Start with the calorie and macro calculator and the workout selection logic, then add integration tests for day progression (Testcontainers + PostgreSQL), and run them in CI.
 
**Platform**
- [ ] **Caching.** Wire `IMemoryCache` into the hot dashboard lookups, or remove it. Move to Redis only if the API runs on more than one instance.
- [ ] **Cross-platform mobile.** Migrate the Kotlin client to Flutter (Dart) for iOS and Android.
- [ ] **Push notifications.** Firebase Cloud Messaging for workout reminders and compliance alerts.
- [ ] **Time zones.** Seed and compare dates in the user's local time instead of UTC.
- [ ] **Production hosting.** Move from the free staging tier to a production tier with high availability.
 
---

## API Documentation Preview
Below is the layout map of the exposed modules as seen on the interactive Swagger UI layer:

![FlexiFit API Swagger Documentation Preview](FlexiFit.Api/wwwroot/images/flexifit_api_swagger_ss.png)

---

## Project Author

**Natajimura**
- GitHub: [@CjConvento](https://github.com/CjConvento)
- LinkedIn: [Cy](https://www.linkedin.com/in/cyconvento/)
- Email: conventocj110@gmail.com

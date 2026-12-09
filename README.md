# FlexiFit API — Personalized Fitness & Nutrition Planning Platform Core

**Status: Active Core Framework** — Authentication, Relational Schema Architecture, Engine Calculation Modules, and API Documentation Layer are operational and verified in staging. Automated test suites and front-end client integrations are currently in progress (see [Roadmap](#engineering--scaling-roadmap)).

An inclusive, high-performance, **REST Web API** engineered to power the entire FlexiFit personalized health ecosystem following enterprise architectural patterns. The backend subsystem leverages a custom, deterministic, rule-based **Mathematical Logic Algorithm** to dynamically compute caloric boundaries, target macronutrient yields, and generate progressive athletic programming—featuring specialized, low-impact exercise tracking matrices designed specifically for user injury mitigation and active rehabilitation.

> **Architectural Design:** While developed as a personal capstone initiative, this project was structured from Day One around service-layer isolation, repository abstractions, automated CI/CD, global exception handling, and modular database boundaries for maintainability and future scalability..

---

## Technology Stack & Core Infrastructure

| Architecture Layer | Core Components / Technologies Used |
|---|---|
| **Backend Engine** | C# / .NET 8 |
| **Data Access / ORM** | Hybrid Data Layer utilizing Entity Framework Core (EF Core 8.0) and Dapper for high-performance direct SQL querying |
| **Database Engine** | **PostgreSQL** (hosted on Supabase Cloud — 38 relational tables) |
| **Authentication Infrastructure** | JSON Web Tokens (JWT Bearer Tokenization) & Firebase Admin SDK |
| **Object Storage** | **Appwrite Storage** (workouts, foods, avatars buckets) |
| **API Blueprint Layer** | Interactive Swagger UI Framework via Swashbuckle OpenAPI Specification |
| **Deployment Platform** | **AlwaysData** (.NET Runtime, auto-deploy from GitHub) |
| **Version Management** | Git Distributed Version Control System with GitHub Workflows |

---

## Relational Database Architecture & Modular Schemas

The data layer is structured using modular relational boundaries with explicit naming conventions and entity table prefixes across **38 database tables** to maintain peak query efficiency and audit tracking at scale:

- **`usr_` (User Profiling & Identity Telemetry):** Manages safe device tokens, customized notification rules, multi-factor onboarding configurations, and atomic historical transaction trails. It utilizes a dedicated tracking structure (`usr_user_profile_versions`) to support profile audit logs without compromising query speeds.
- **`ntr_` (Intelligent Nutrition Calculation Subsystem):** Maps automated allergy matrix systems (`ntr_user_allergies`), food database indexes, daily macro-tracking logs, and programmatic caloric calculations.
- **`wrk_` & `wkt_` (Workout Regimens & Athletic Progressions):** Houses the relational database layout for complex exercise templates, custom difficulty progression models (spanning Tiers 1 through 10), and rule-based physical condition filtering variables.

---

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

## Engineering & Security Architecture

1. **Hybrid Identity & Token Verification:** Secures authentication by validating client-side tokens via the Firebase Admin SDK and cross-referencing user records against the primary relational database to prevent unauthorized access.
2. **Role-Based Access Control (RBAC):** Protects REST API endpoints using granular JWT authorization policies, enforcing strict permission boundaries between `USER` and `ADMIN` roles.
3. **In-Memory Caching:** Reduces database load and latency on high-frequency configuration queries by implementing localized caching (`IMemoryCache`), bypassing redundant database round-trips.
4. **IAutomated CI/CD Deployment Pipeline:** Streamlines continuous delivery using GitHub Actions to automatically build, deploy, and restart the .NET API on AlwaysData cloud hosting with live version verification.

---

## Local Staging Setup & Execution Framework

### Environment Prerequisites
Ensure your local terminal contains the following runtime libraries prior to local setup:
- [.NET Core 8.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- PostgreSQL
- Integrated Development Environment (Visual Studio 2022 / VS Code)

### Installation Instructions

1. **Clone the repository locally:**
   ```bash
   git clone https://github.com/CjConvento/FlexiFit.Api
   cd FlexiFit.Api
   ```

2. **Configure Application Overlays:**
   Establish your own customized data endpoints inside `appsettings.Development.json` using the global workspace template.
   - **JWT Key Layer:** Insert a reliable 256-bit secure secret passphrase inside `JwtSettings:Secret`.
   - **Firebase Credentials:** Download your secure administration workspace profile configuration private key (`.json`) straight from the Firebase Console (**Project Settings > Service Accounts**) and link the exact filepath into your application runtime configs.

3. **Establish Core Connection Metrics:**
   Map your target database configuration strings pointing to your PostgreSQL instance inside the designated properties of `ConnectionStrings:DefaultConnection`.

---

## Running the Staging Web API

Initialize compilation workflows by firing these commands inside your terminal workspace:

1. **Purge legacy compilation cached parameters:**
   ```powershell
   dotnet clean
   ```

2. **Launch the core system execution loop:**
   ```powershell
   dotnet run
   ```

> **Local Host Note:** Once the terminal logs confirm that the server boot configuration is complete, the application hosting pipeline will run locally on your machine. You can view your localized endpoints directly via your environment's default hosting ports.

---

## Current Hosting Status

> **⚠️ Under Development:** The API is hosted on **AlwaysData**, connected to **Supabase PostgreSQL** (database) and **Appwrite Storage** (file assets).

| Component | URL | Status |
| :--- | :--- | :--- |
| **API (Public Swagger U)** | `https://flexifitapi.alwaysdata.net/swagger/index.html` |  Live |
| **Admin Panel** | `https://flexifitadminpanel.onrender.com` |  Live |
| **Database** | Supabase PostgreSQL (IPv4 Connection Pooler) |  38 tables |
| **Storage** | Appwrite Cloud (`sgp.cloud.appwrite.io`) |  3 buckets |

---

## Connected Applications & Client Ecosystem

To view how this backend services cluster connects with consumer-facing environments, you may explore the corresponding repository tracking branches:

| Subsystem Component | Target Access Gateway Link | Operational Context & Framework |
| :--- | :--- | :--- |
| **Mobile Client App** | [Explore Frontend App Source](https://github.com/CjConvento/FlexiFitApp_Initial) | **Native Android Application Architecture** built using Kotlin to integrate seamlessly with our C# Web API endpoints, handling user data sessions via secure JWT bearer tokens. |

---

## Engineering & Scaling Roadmap

- [ ] **Automated Test Suites (`xUnit`):** Implementing unit and integration tests for the deterministic caloric/macro calculation engine, injury-mitigation rules, and core API endpoints within the GitHub Actions CI/CD pipeline.
- [ ] **Cross-Platform Mobile Interface Migration:** Shifting the native Kotlin frontend implementation layer to a cross-platform **Flutter (Dart)** codebase to support unified iOS and Android deployment from a single source.
- [ ] **Distributed Caching Migration:** Migrating the existing in-memory caching framework (`IMemoryCache`) into a **Redis Distributed Cache** to isolate application runtime memory, preserve cache state across host restarts, and enable stateless load balancing.
- [ ] **Real-Time Notifications & Compliance Alerts:** Integrating **Firebase Cloud Messaging (FCM)** to power automated workout compliance notifications and user telemetry alert loops.
- [ ] **Horizontal Scaling & Production Infrastructure:** Transitioning from AlwaysData free/staging tier to a production tier with auto-scaling instances and managed high availability.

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

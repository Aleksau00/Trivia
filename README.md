# Daily Trivia

A daily trivia habit app: one timed 5-question Daily Challenge from the topics you pick, practice rounds, streaks, XP and leaderboards. Android first.

The product spec is [prd.md](prd.md). Rules for AI coding agents are in [AGENTS.md](AGENTS.md); [CLAUDE.md](CLAUDE.md) imports them for Claude Code. This repository is in **Phase 1, milestone M0 (foundations)**: the app shell, API, database and CI are set up; no game features exist yet.

## Stack

| Part | Tech | Folder |
|---|---|---|
| Mobile app | Angular 22 + Ionic 9 + Capacitor 9 (Android) | `web/projects/mobile`, `web/android` |
| Admin app | Angular 22 | `web/projects/admin` |
| Shared code | Generated API client (ng-openapi-gen) | `web/projects/shared` |
| API | ASP.NET Core, .NET 10 LTS, minimal APIs, built-in OpenAPI | `api/src` |
| Database | PostgreSQL 18 + EF Core 10 (snake_case naming) | `docker-compose.yml`, `api/src/DailyTrivia.Infrastructure` |
| Tests | xUnit v3 + Testcontainers (API), Vitest (web) | `api/tests`, `*.spec.ts` |

## Prerequisites

| Tool | Version | Needed for |
|---|---|---|
| Node.js | 24.15 or newer (24 LTS) | Angular 22 and Capacitor 9 |
| .NET SDK | 10.0.100 or newer | API |
| Docker Desktop | current | PostgreSQL and the API integration tests |
| Android Studio | Otter (2025.2.1) or newer, with Android SDK platform 37 | Building and running the Android app (it bundles a JDK) |

## Quick start

1. Start PostgreSQL:
   ```powershell
   docker compose up -d
   ```
2. Run the API. In Development it applies migrations and seeds the 8 topics on startup:
   ```powershell
   dotnet run --project api/src/DailyTrivia.Api
   ```
   It listens on http://localhost:5080. Check http://localhost:5080/health and http://localhost:5080/api/topics; the OpenAPI document is at http://localhost:5080/openapi/v1.json.
3. Install web dependencies (first time only):
   ```powershell
   cd web; npm install
   ```
4. Run the mobile app in the browser at http://localhost:4200:
   ```powershell
   npm run start:mobile
   ```
   The Today tab should say "Connected to http://localhost:5080: 8 topics".
5. Run the admin app at http://localhost:4300:
   ```powershell
   npm run start:admin
   ```

## Run on Android

1. Build the web app and copy it into the Android project:
   ```powershell
   npm run android:sync
   ```
2. Open the project in Android Studio and run it on an emulator:
   ```powershell
   npm run android:open
   ```

How the app reaches the API:
- **Emulator:** automatically uses `http://10.0.2.2:5080`, the emulator's alias for your PC.
- **Physical phone (USB or Wi-Fi):**
  1. Set `apiUrl` in `web/projects/mobile/src/environments/environment.ts` to your PC's LAN address, e.g. `http://192.168.1.20:5080`.
  2. Add that IP to `web/android/app/src/debug/res/xml/network_security_config.xml`.
  3. Start the API listening on all interfaces: `dotnet run --project api/src/DailyTrivia.Api --urls http://0.0.0.0:5080`, and allow it through Windows Firewall when prompted.

Plain HTTP to the local API is allowed in **debug builds only**, through `android/app/src/debug`. Release builds keep Android's HTTPS-only default.

## Everyday commands

| Task | Command (from the folder shown) |
|---|---|
| API tests | `api`: `dotnet test` (integration tests are skipped when Docker isn't running) |
| Web tests | `web`: `npm test` |
| Add a database migration | `api`: `dotnet ef migrations add <Name> --project src/DailyTrivia.Infrastructure --startup-project src/DailyTrivia.Api --output-dir Persistence/Migrations` |
| Regenerate the TypeScript API client | `api`: `dotnet build`, then `web`: `npm run generate:api` |
| pgAdmin (optional) | repo root: `docker compose --profile tools up -d`, then http://localhost:5050 |

**API contract flow:** building the API writes `api/openapi/daily-trivia-api.json`, and `npm run generate:api` turns it into the typed client in `web/projects/shared/src/lib/api`. Both are committed. CI fails if either is out of date.

Call the API from Angular like this:
```ts
const topics = await inject(Api).invoke(getTopics); // TopicDto[]
```

## Repository layout

```
prd.md                    product requirements
docs/adr/                 architecture decision records
docker-compose.yml        PostgreSQL (+ optional pgAdmin) for local development
api/
  src/DailyTrivia.Api              endpoints, startup (Features/<Area>/...)
  src/DailyTrivia.Domain           entities and domain rules
  src/DailyTrivia.Infrastructure   EF Core DbContext, configurations, migrations
  tests/DailyTrivia.Api.Tests      unit + integration tests
  openapi/                         generated OpenAPI document (committed)
web/
  projects/mobile         Ionic app (tabs: Today, Practice, Leaderboards, Profile)
  projects/admin          admin web app
  projects/shared         generated API client and shared code (@daily-trivia/shared)
  android/                Capacitor Android project
  capacitor.config.ts
.github/workflows/ci.yml  build + test API and web, assemble a debug APK
```

## Notes

- The Android `appId` (`com.dailytrivia.app`) becomes permanent once the app is published on Google Play. Confirm it together with the app name (PRD O1) before the first upload.
- The local database credentials in `docker-compose.yml` and `appsettings.Development.json` are for local development only.

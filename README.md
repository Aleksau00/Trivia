# Daily Trivia

> Learn something new every day, in about two minutes.

Daily Trivia is a mobile quiz app built around a daily habit. Once a day you get a **Daily Challenge**: 5 timed questions that ramp from easy to hard, drawn only from the topics you picked. Every answer comes with a short explanation, so even a wrong answer teaches you something. Streaks, XP, topic mastery, achievements and leaderboards make your progress visible.

**Platform:** Android (Google Play) first; iOS later.
**Status:** early development, Phase 1, milestone **M0 (foundations)**. The app shell, API, database and CI are in place; no game features exist yet. See the [roadmap](#roadmap).

## Features (planned for the first release)

- **Daily Challenge:** 5 questions a day, 20 s each. Points are weighted by difficulty, with a speed bonus.
- **Your topics:**
  - Pick from Science, History, Geography, Arts & Literature, Entertainment, Sports, Nature & Animals and Technology.
  - You never get questions from topics you didn't choose.
- **Learn as you play:** a 1–2 sentence explanation after every answer, and questions you got wrong come back later for review.
- **Practice:** 3 untimed practice rounds a day, plus 2 more unlockable with optional rewarded ads.
- **Progress:**
  - streaks, with freezes and a 48-hour restore
  - XP and levels
  - topic mastery
  - achievements
- **Competition:** daily and weekly leaderboards, plus a spoiler-free result card to share.
- **Guest first:** play immediately with no sign-up, and link a Google account later to back up your progress.

The full specification is in [prd.md](prd.md).

## Tech stack

| Part | Technology | Folder |
|---|---|---|
| Mobile app | Angular 22, Ionic 9, Capacitor 9 (Android) | `web/projects/mobile`, `web/android` |
| Admin app | Angular 22 | `web/projects/admin` |
| Shared code | Typed API client generated from OpenAPI (ng-openapi-gen) | `web/projects/shared` |
| API | ASP.NET Core on .NET 10 (LTS), minimal APIs | `api/src` |
| Database | PostgreSQL 18, EF Core 10 | `docker-compose.yml`, `api/src/DailyTrivia.Infrastructure` |
| Tests | xUnit v3 + Testcontainers (API), Vitest (web) | `api/tests`, `*.spec.ts` |
| CI | GitHub Actions: build and test, debug APK | `.github/workflows/ci.yml` |

## Getting started

### Prerequisites

| Tool | Version | Needed for |
|---|---|---|
| [Node.js](https://nodejs.org/) | 24.15 or newer | Angular and Capacitor |
| [.NET SDK](https://dotnet.microsoft.com/download) | 10.0.100 or newer | The API |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | current | PostgreSQL and the API integration tests |
| [Android Studio](https://developer.android.com/studio) | Otter (2025.2.1) or newer, Android SDK platform 37 | Building and running the Android app (it includes a JDK) |

### Run it locally

1. **Start PostgreSQL** from the repository root:
   ```powershell
   docker compose up -d
   ```
2. **Run the API.** In Development it applies migrations and seeds the topics plus 48 sample questions on startup:
   ```powershell
   dotnet run --project api/src/DailyTrivia.Api
   ```
   Optional: give the API a fixed token-signing key, so sign-ins survive API restarts. Without one, Development uses a temporary key and the app quietly refreshes its tokens.
   ```powershell
   $key = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($key)
   dotnet user-secrets set "Auth:SigningKey" ([Convert]::ToBase64String($key)) --project api/src/DailyTrivia.Api
   ```
   Check that it works:
   - http://localhost:5080/health
   - http://localhost:5080/api/topics
   - http://localhost:5080/openapi/v1.json
3. **Install the web dependencies** (first time only):
   ```powershell
   cd web; npm install
   ```
4. **Run the mobile app** in the browser at http://localhost:4200:
   ```powershell
   npm run start:mobile
   ```
   On first launch the app creates a guest account, asks for your topics, then shows today's Daily Challenge.
   The sample questions cover about one day of play per topic. Import more with the content tool (step 6).
5. **Run the admin app** at http://localhost:4300. First, from the repository root, give the API an admin account. It is kept in user secrets, outside the repository; without one, sign-in answers "No admin account is configured".
   ```powershell
   dotnet user-secrets set "Admin:Email" "you@example.com" --project api/src/DailyTrivia.Api
   ```
   ```powershell
   dotnet user-secrets set "Admin:Password" "<a long password>" --project api/src/DailyTrivia.Api
   ```
   Restart the API, then from `web/`:
   ```powershell
   npm run start:admin
   ```
   Sign in to see the content dashboard, the question bank and the review queue. In the review queue, <kbd>A</kbd> approves, <kbd>R</kbd> rejects, <kbd>S</kbd> skips and <kbd>E</kbd> opens the editor.
6. **Import questions from Open Trivia DB** (optional). With PostgreSQL running and the API started once (so migrations are applied), from the repository root:
   ```powershell
   dotnet run --project api/tools/DailyTrivia.ContentTool -- import-opentdb --dry-run
   ```
   Drop `--dry-run` to save. Options: `--per-category N` (default 50), `--similarity X` (near-duplicate threshold, default 0.8) and `--category "Mythology,Politics"` (only those categories).
   - Mythology goes to Arts & Literature and Politics to History. General Knowledge questions arrive with **no topic yet**: Claude picks one when it enriches them (step 7), or set it in the editor. A question can't be approved without a topic.
   - Questions arrive as **drafts without explanations**. Step 7 drafts them with Claude, or write them in the review queue.
   - Open Trivia DB allows one request every 5 seconds, so a full import takes a few minutes.
   - Its questions are licensed CC BY-SA 4.0; the attribution is stored with each question.
7. **Draft explanations with Claude** (optional, uses the Claude API and costs money). Sign in once with a Claude Console account (separate from claude.ai), or set `ANTHROPIC_API_KEY`:
   ```powershell
   ant auth login
   ```
   If Claude Code ever warns that its own `/login` is expiring or has ended, run `/login` in Claude Code first. Otherwise Claude Code can switch to this sign-in without asking, which bills the conversation to the Console organization.

   `ant` has no Windows installer. On Windows, create a key at [platform.claude.com/settings/keys](https://platform.claude.com/settings/keys) instead and store it as a user secret (the first quoted value stays exactly `Anthropic:ApiKey`; the key goes in the second):
   ```powershell
   dotnet user-secrets set "Anthropic:ApiKey" "<key>" --project api/tools/DailyTrivia.ContentTool
   ```

   Then send a batch of questions. A batch is spread evenly over topics and difficulties; `--topic history,sports` (or `--topic unassigned`) narrows it. Start with a pilot of 10 to see the real cost per question:
   ```powershell
   dotnet run --project api/tools/DailyTrivia.ContentTool -- enrich --limit 10
   ```
   Safeguards against surprise costs:
   - Before sending, it shows the estimated and the **maximum** cost and asks `Send them? [y/N]`. `--dry-run` shows the same and calls nothing.
   - A batch takes 50 questions by default and at most 200. Each question may use at most 4,000 output tokens (`--max-tokens`), which caps the maximum cost.
   - The prices it assumes are in `api/tools/DailyTrivia.ContentTool/appsettings.json`; update them if Anthropic's pricing changes.
   - In the [Claude Console](https://platform.claude.com), keep **auto-reload off** under Billing: then you can never spend more than the credits you added.
   Batches run at half price and usually finish within an hour, sometimes longer. Apply the results with:
   ```powershell
   dotnet run --project api/tools/DailyTrivia.ContentTool -- collect --wait
   ```
   Or skip the queue with `--now`: answers arrive within minutes and go straight to the review queue, with no `collect` step. It uses Claude Sonnet 5.5 at the standard price, which costs about the same per question as an Opus batch:
   ```powershell
   dotnet run --project api/tools/DailyTrivia.ContentTool -- enrich --now --limit 50
   ```
   Enriched questions move to the review queue. Each one shows Claude's check: whether it agrees with the marked answer, a difficulty estimate, a better topic, quality issues and weak wrong options. **Check the facts before approving**: nothing reaches players without your approval.

### Run on Android

1. From `web/`, build the app and copy it into the Android project:
   ```powershell
   npm run android:sync
   ```
2. Open the project in Android Studio and run it on an emulator:
   ```powershell
   npm run android:open
   ```

How the app reaches the API:
- **Emulator:** automatically uses `http://10.0.2.2:5080`, the emulator's alias for your PC.
- **Physical phone:**
  1. Set `apiUrl` in `web/projects/mobile/src/environments/environment.ts` to your PC's LAN address, e.g. `http://192.168.1.20:5080`.
  2. Add that IP to `web/android/app/src/debug/res/xml/network_security_config.xml`.
  3. Start the API with `--urls http://0.0.0.0:5080`.

Plain HTTP to the local API is allowed in debug builds only.

## Everyday commands

| Task | Folder | Command |
|---|---|---|
| API tests | `api/` | `dotnet test` (integration tests are skipped when Docker isn't running) |
| Web tests | `web/` | `npm test` |
| Add a database migration | `api/` | `dotnet ef migrations add <Name> --project src/DailyTrivia.Infrastructure --startup-project src/DailyTrivia.Api --output-dir Persistence/Migrations` |
| Regenerate the TypeScript API client | `api/`, then `web/` | `dotnet build`, then `npm run generate:api` |
| pgAdmin (optional) | root | `docker compose --profile tools up -d`, then http://localhost:5050 |

**API contract flow:**
1. Building the API writes `api/openapi/daily-trivia-api.json`.
2. `npm run generate:api` turns it into the typed client in `web/projects/shared/src/lib/api`.
3. Both are committed, and CI fails if either is out of date.

## Project layout

```
prd.md                    product requirements (source of truth)
AGENTS.md, CLAUDE.md      rules for AI coding agents
docs/adr/                 architecture decision records
docker-compose.yml        local PostgreSQL (+ optional pgAdmin)
api/
  src/DailyTrivia.Api              endpoints and startup (Features/<Area>/...)
  src/DailyTrivia.Domain           entities and domain rules
  src/DailyTrivia.Infrastructure   EF Core DbContext, configurations, migrations
  tests/DailyTrivia.Api.Tests      unit and integration tests
  tools/DailyTrivia.ContentTool    command-line content importer (Open Trivia DB)
  openapi/                         generated OpenAPI document
web/
  projects/mobile         Ionic app (Today, Practice, Leaderboards, Profile)
  projects/admin          admin web app
  projects/shared         generated API client and shared code
  android/                Capacitor Android project
.github/workflows/ci.yml  continuous integration
```

## Roadmap

| Milestone | Scope | Status |
|---|---|---|
| M0 Foundations | Repository, API skeleton, database, app shell, CI | ✅ Done |
| M1 Playable daily | Question bank and admin, daily engine, quiz screens, guest accounts | Next |
| M2 Habit loop | Streaks, XP, practice, onboarding, notifications, image questions | Planned |
| M3 Progress and competition | Stats, achievements, leaderboards, sharing, Google sign-in, rewarded ads | Planned |
| M4 Feature-complete | Polish, accessibility, testing, a 750-question content bank | Planned |
| Phase 2 | Hosting, Play Console setup, closed testing, public launch | Later |

## Contributing

- Branch from `main` for each piece of work (e.g. `m1/daily-engine`) and merge back when tests pass. Don't commit directly to `main`.
- Rules for AI coding assistants are in [AGENTS.md](AGENTS.md), and they apply to human contributors too. They cover conventions, the definition of done and git rules.
- Record decisions that change the PRD in `docs/adr/`.

## Security

- **Never commit secrets.** `.gitignore` blocks common secret files: `.env`, private keys and certificates, Android keystores, `google-services.json`, service-account files and local appsettings.
- **Local API keys and the admin password:** keep them in .NET user secrets, which are stored outside the repository:
  ```powershell
  dotnet user-secrets set "Anthropic:ApiKey" "<key>" --project api/tools/DailyTrivia.ContentTool
  ```
- **Leaked secrets:** if a secret is ever committed, **rotate it** (issue a new key or password). Deleting the file later doesn't remove it from git history.
- **Development credentials:** the database credentials in `docker-compose.yml` and `appsettings.Development.json` work only on your machine and must never be reused in production.

## License

No license has been chosen yet, so all rights are reserved by default.

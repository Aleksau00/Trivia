# AGENTS.md

Rules for AI coding agents working in this repository. Human setup instructions are in [README.md](README.md).

## Source of truth

- [prd.md](prd.md) defines what to build. Cite requirement IDs (e.g. `FR-D9`) in code comments, tests and commit messages where relevant.
- This is a personal app (ADR 0004): it runs offline on the owner's phone, and nothing may cost money. Don't add a server, accounts, network calls or paid services.
- The current milestone and its exit criteria are in PRD §17.2. Don't build features from a later milestone unless asked.
- If an implementation has to deviate from the PRD (a version, a rule, a number), don't do it silently:
  1. Record the decision in `docs/adr/NNNN-title.md`.
  2. Update the affected PRD section in the same change.
- Tunable numbers (timer, points, caps, intervals) come from PRD Appendix B and live in `web/projects/mobile/src/app/game/game-config.ts`. Don't repeat them elsewhere.

## Commands

Run from the folder shown. First time: `dotnet tool restore` in `api/` and `npm install` in `web/`.

| Task | Folder | Command |
|---|---|---|
| Start PostgreSQL | root | `docker compose up -d` |
| Run the admin API (http://localhost:5080) | root | `dotnet run --project api/src/DailyTrivia.Api` |
| API build / tests | `api/` | `dotnet build` / `dotnet test` |
| Add a migration | `api/` | `dotnet ef migrations add <Name> --project src/DailyTrivia.Infrastructure --startup-project src/DailyTrivia.Api --output-dir Persistence/Migrations` |
| Web tests | `web/` | `npm test` |
| Web builds | `web/` | `npm run build:mobile` and `npm run build:admin` |
| Run mobile / admin in the browser | `web/` | `npm run start:mobile` (4200) / `npm run start:admin` (4300) |
| Regenerate the admin API client | `api/`, then `web/` | `dotnet build`, then `npm run generate:api` |
| Android: copy web build, open Studio | `web/` | `npm run android:sync`, then `npm run android:open` |
| Export the questions that ship in the app | root | `dotnet run --project api/tools/DailyTrivia.ContentTool -- export`, then commit `questions.json` |
| Draft explanations in Claude Code (free) | root | `dotnet run --project api/tools/DailyTrivia.ContentTool -- draft-export`, write the answers file it names, then `-- draft-import <file>` and `-- export` |
| Import Open Trivia DB questions | root | `dotnet run --project api/tools/DailyTrivia.ContentTool -- import-opentdb --dry-run` (drop `--dry-run` to save) |
| Draft through the paid API (only if the owner asks) | root | `dotnet run --project api/tools/DailyTrivia.ContentTool -- enrich`, later `-- collect --wait`; or `-- enrich --now` for results within minutes (needs `ant auth login`, `ANTHROPIC_API_KEY` or the `Anthropic:ApiKey` user secret; costs money) |

## API conventions (`api/`)

- **Scope:** the API serves only the admin app on the owner's PC. Game logic lives in the phone app.
- **Structure:** a modular monolith. Endpoints go in `src/DailyTrivia.Api/Features/<Area>/<Area>Endpoints.cs`.
  - Minimal APIs with `MapGroup`, `WithTags`, `WithName` (the name becomes the TS function name) and typed results such as `Task<Ok<T>>`, so the OpenAPI document has real schemas.
  - No controllers.
- **Layers:** entities and domain rules go in `DailyTrivia.Domain`, which has no EF or ASP.NET dependencies. EF configuration and migrations go in `DailyTrivia.Infrastructure`.
- **Database:**
  - Table and column names are snake_case, set by the naming convention; give table names explicitly in `IEntityTypeConfiguration`.
  - Every schema change ships with a migration in the same change. Never edit a migration after it's committed; add a new one.
- **Build and tests:**
  - `TreatWarningsAsErrors` is on. Fix analyzer warnings rather than suppressing them; if a rule is genuinely wrong for this project, change it in `.editorconfig` with a comment.
  - Tests use xUnit v3. Integration tests use `ApiFactory`, which runs PostgreSQL in Testcontainers; they skip locally without Docker but are required in CI.
  - Every new endpoint needs at least one integration test.

## Web conventions (`web/`)

- **Angular 22:** standalone components, signals, zoneless change detection, built-in control flow (`@if`, `@for`).
- **Ionic 9:** import components from `@ionic/angular` (Ionic 9's standalone entry point) and register icons with `addIcons`.
- **Game logic:** plain TypeScript in `projects/mobile/src/app/game`, with no UI dependencies, and unit-tested. Screens go through `GameService`.
- **Saved progress:** a new version must read what older versions saved (PRD §13.3). Never discard data it can't read.
- **Generated API client** (admin app only):
  - Never hand-edit `projects/shared/src/lib/api/`; it's generated.
  - Call the API through it: `await inject(Api).invoke(getTopics)`.
  - After any API change, rebuild the API and run `npm run generate:api`. Commit `api/openapi/` and the regenerated client together; CI fails on drift.
- **Sharing code:** `projects/shared` holds the generated client, imported from `@daily-trivia/shared`.
- **Mobile constraints:**
  - The mobile app is portrait-only, phone-sized and fully offline (PRD §14).
  - Every control needs an accessible label, and right/wrong must never be shown by color alone (PRD §12.5).
  - Colours, type, icons, animation, sound and the owl mascot follow [docs/design.md](docs/design.md).
- **Capacitor and Android:**
  - Capacitor lives at the workspace root (`web/capacitor.config.ts`, `web/android/`); run `cap` commands from `web/`.
  - Edit native Android files only when the task requires it.

## Known pitfalls in this environment (Windows)

- **Encoding:** write text files as UTF-8 **without** a byte-order mark. Windows PowerShell 5.1's `Set-Content -Encoding utf8` adds one, which breaks JSON tooling. Prefer the editor tools, or `[IO.File]::WriteAllText` with `UTF8Encoding($false)`.
- **Toolchain versions:** Angular 22 needs Node 24.15 or newer. The .NET SDK is pinned by `api/global.json`; `dotnet test` uses Microsoft.Testing.Platform.
- **Android builds:** this PC has no Java or Android SDK, so GitHub Actions builds the APK.

## Definition of done

1. API tests and web tests pass, and both web apps build.
2. New behavior has tests: unit tests for rules such as scoring, composition and streaks, and integration tests for endpoints.
3. The OpenAPI document and generated client are current.
4. The PRD or an ADR is updated if a decision changed. The README is updated if setup or commands changed.
5. UI changes pass the checklist in [docs/design.md](docs/design.md).

## Git

- Commit only when asked. Work on a feature branch per epic or milestone (e.g. `m1/daily-engine`), not directly on `main`.
- Commit messages: an imperative summary line of 72 characters or fewer, then a body explaining what and why.
- Never commit secrets: API keys (including the Claude API key used by the content pipeline), signing keystores, `.env` files or `CLAUDE.local.md`. The local database credentials in `docker-compose.yml` are dev-only and fine.

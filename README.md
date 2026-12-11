# Kvizu

> Learn something new every day, in about two minutes.

A personal quiz app for Android. Once a day it asks you 5 timed questions, easy to hard, from the topics you picked, with an explanation after the answer where one has been written.

It runs entirely on the phone: no account, no server, no internet connection and nothing to pay for.

**Status:** finished. The daily challenge, practice, streaks, stats, achievements, reminders, backup and Serbian are built; 120 questions are translated so far ([ADR 0009](docs/adr/0009-kvizu-final-version.md)). The full specification is in [prd.md](prd.md).

## Put it on your phone

GitHub builds the app for you, so you don't need Android Studio.

### 1. Create your signing key (once)

Android only installs an update over an app signed with the same key, so you make one key and keep it forever. With Docker Desktop running:

```powershell
docker run -it --rm -v "$HOME\daily-trivia-signing:/key" eclipse-temurin:21-jre keytool -genkeypair -keystore /key/daily-trivia.jks -alias daily-trivia -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Daily Trivia"
```

It asks you to choose a password.

**Back up the `daily-trivia-signing` folder (in your user folder) and the password** somewhere private. If you lose either, a new version can only be installed after uninstalling the app, which erases your progress. Never put them in the repository.

### 2. Give GitHub the key (once)

From the repository folder:

```powershell
gh secret set ANDROID_KEYSTORE_BASE64 --body ([Convert]::ToBase64String([IO.File]::ReadAllBytes("$HOME\daily-trivia-signing\daily-trivia.jks")))
```

This one asks for the password you chose:

```powershell
gh secret set ANDROID_KEYSTORE_PASSWORD
```

### 3. Install

Every push to `main` builds the app and publishes it under [Releases](https://github.com/Aleksau00/Trivia/releases), which takes a few minutes. To build again without a change, use **Actions → CI → Run workflow** on GitHub.

On your phone, open the Releases page, download the `.apk` file and open it. Android asks once to allow installs from your browser. A newer version installs over the old one and keeps your progress.

Until the key is set up, GitHub only produces a debug build (under the run's **Artifacts**). It's fine for a quick try, but a later build won't install over it.

## Manage the questions (on your PC)

The questions are packed inside the app, in `web/projects/mobile/public/content/questions.json`. You only need this section to change them. It needs Docker Desktop and the .NET SDK.

Start the database:

```powershell
docker compose up -d
```

Run the API once after pulling changes, so the database is up to date. Stop it with <kbd>Ctrl</kbd>+<kbd>C</kbd> unless you want the admin app:

```powershell
dotnet run --project api/src/DailyTrivia.Api
```

After any change to the questions, export them, then commit the file and merge it to `main` to get a new version of the app:

```powershell
dotnet run --project api/tools/DailyTrivia.ContentTool -- export
```

The export includes every approved question, plus unreviewed ones that have a topic and that Claude didn't flag as doubtful. Reviewing is optional: if a question turns out to be wrong while you play, tap **This question is wrong** and you won't get it again.

### Add explanations for free with Claude Code

This uses your Claude subscription. It never calls the paid API.

1. Write a batch of questions that have no explanation yet to `drafts/`:
   ```powershell
   dotnet run --project api/tools/DailyTrivia.ContentTool -- draft-export --limit 50
   ```
2. Ask Claude Code to "answer the new batch in drafts". Don't open the files if you'd rather not see the answers before you play.
3. Import the answers, using the file name that step 1 printed:
   ```powershell
   dotnet run --project api/tools/DailyTrivia.ContentTool -- draft-import drafts/batch-NAME.answers.json
   ```
4. Run `export` again.

`--topic history,sports` (or `--topic unassigned`) narrows a batch.

### Import more questions from Open Trivia DB

```powershell
dotnet run --project api/tools/DailyTrivia.ContentTool -- import-opentdb --dry-run
```

Drop `--dry-run` to save. Options: `--per-category N` (default 50), `--similarity X` (near-duplicate threshold, default 0.8) and `--category "Mythology,Politics"` (only those categories).

- Mythology goes to Arts & Literature and Politics to History. General Knowledge questions arrive with **no topic**, and stay out of the app until Claude picks one while drafting, or you set it in the admin app.
- Open Trivia DB allows one request every 5 seconds, so a full import takes a few minutes.
- Its questions are licensed CC BY-SA 4.0. The attribution is stored with each question and shown in the app.

### Review and edit questions (optional)

The admin app needs an account, kept in user secrets outside the repository:

```powershell
dotnet user-secrets set "Admin:Email" "you@example.com" --project api/src/DailyTrivia.Api
```

```powershell
dotnet user-secrets set "Admin:Password" "<a long password>" --project api/src/DailyTrivia.Api
```

Start the API, then in `web/` run `npm run start:admin` and open http://localhost:4300. In the review queue, <kbd>A</kbd> approves, <kbd>R</kbd> rejects, <kbd>S</kbd> skips and <kbd>E</kbd> opens the editor.

Optional: give the API a fixed token-signing key, so you stay signed in when it restarts.

```powershell
$key = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($key); dotnet user-secrets set "Auth:SigningKey" ([Convert]::ToBase64String($key)) --project api/src/DailyTrivia.Api
```

### Paid alternative: draft through the Claude API

**This costs money**; the Claude Code route above doesn't. `enrich` sends the same questions to the Claude API. It needs a key from [platform.claude.com/settings/keys](https://platform.claude.com/settings/keys) (or `ant auth login`):

```powershell
dotnet user-secrets set "Anthropic:ApiKey" "<key>" --project api/tools/DailyTrivia.ContentTool
```

```powershell
dotnet run --project api/tools/DailyTrivia.ContentTool -- enrich --limit 10
```

- It shows the estimated and the **maximum** cost and asks before sending. `--dry-run` shows the same and calls nothing.
- Apply a batch's results with `-- collect --wait`, or use `enrich --now` to get them within minutes.
- Keep **auto-reload off** under Billing in the Claude Console, so you can't spend more than the credit you added.

## Development

| Tool | Version | Needed for |
|---|---|---|
| [Node.js](https://nodejs.org/) | 24.15 or newer | The app |
| [.NET SDK](https://dotnet.microsoft.com/download) | 10.0.100 or newer | The content tool and admin API |
| [Docker Desktop](https://www.docker.com/products/docker-desktop/) | current | The question database and API tests |
| [Android Studio](https://developer.android.com/studio) | Otter (2025.2.1) or newer, SDK platform 37 | Optional: running the app on an emulator |

To try the app in the browser, with no database or API, run this in `web/` and open http://localhost:4200:

```powershell
npm install
```

```powershell
npm run start:mobile
```

On an emulator: `npm run android:sync`, then `npm run android:open`.

| Task | Folder | Command |
|---|---|---|
| API tests | `api/` | `dotnet test` (integration tests are skipped when Docker isn't running) |
| Web tests | `web/` | `npm test` |
| Add a database migration | `api/` | `dotnet ef migrations add <Name> --project src/DailyTrivia.Infrastructure --startup-project src/DailyTrivia.Api --output-dir Persistence/Migrations` |
| Regenerate the admin API client | `api/`, then `web/` | `dotnet build`, then `npm run generate:api` |
| pgAdmin (optional) | root | `docker compose --profile tools up -d`, then http://localhost:5050 |

Building the API writes `api/openapi/daily-trivia-api.json`, and `npm run generate:api` turns it into the typed client in `web/projects/shared/src/lib/api`. Both are committed, and CI fails if either is out of date.

## How it's built

| Part | Technology | Folder |
|---|---|---|
| Phone app, including all game logic | Angular 22, Ionic 9, Capacitor 9 | `web/projects/mobile`, `web/android` |
| Admin app | Angular 22 | `web/projects/admin` |
| Admin API client | Generated from OpenAPI (ng-openapi-gen) | `web/projects/shared` |
| Admin API | ASP.NET Core on .NET 10, minimal APIs | `api/src` |
| Content tool | .NET command line | `api/tools/DailyTrivia.ContentTool` |
| Question database | PostgreSQL 18, EF Core 10 | `docker-compose.yml`, `api/src/DailyTrivia.Infrastructure` |
| CI and releases | GitHub Actions and GitHub Releases | `.github/workflows/ci.yml` |

The game rules are in `web/projects/mobile/src/app/game`; the timer, points and review intervals are set in `game-config.ts`.

## Roadmap

| Milestone | Scope | Status |
|---|---|---|
| M0 Foundations | Repository, API, database, app shell, CI | ✅ Done |
| M1 Playable daily | Question bank, admin app, daily quiz | ✅ Done |
| P1 On your phone | Offline app with bundled questions, installable APK | ✅ Done |
| M2 Habit loop | Streaks, XP, practice with mistake review, reminders | ✅ Done |
| M3 Progress | Stats, topic mastery, achievements, share card | ✅ Done |
| M4 Polish | Theme, animations, accessibility options, progress backup | ✅ Done |
| M5 Serbian | The app in Serbian | ✅ Done (120 questions translated) |

## Contributing

- Branch from `main` for each piece of work and merge back when tests pass. Don't commit directly to `main`.
- Rules for AI coding assistants are in [AGENTS.md](AGENTS.md).
- Record decisions that change the PRD in `docs/adr/`.

## Security

- **Never commit secrets.** `.gitignore` blocks the usual ones, including `.env` files, private keys and Android keystores.
- **API keys and the admin password** go in .NET user secrets, which are stored outside the repository.
- **Leaked secrets:** if one is ever committed, **rotate it**. Deleting the file later doesn't remove it from git history.
- **Development credentials:** the database password in `docker-compose.yml` works only on your machine.

## License

No license has been chosen for the code, so all rights are reserved by default. Questions imported from [Open Trivia DB](https://opentdb.com) are shared under [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/).

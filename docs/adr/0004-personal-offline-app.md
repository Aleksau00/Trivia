# ADR 0004: A personal, offline app

- **Status:** accepted
- **Date:** 2026-12-10

## Context

PRD 1.1 described a public product: a Google Play release, a hosted API, accounts, leaderboards, rewarded ads and a battle pass. The owner has decided the app is for **their own phone only**, to play a daily quiz, and that it must **cost nothing**: no hosting, no store fees, no paid services. They want to download an APK and install it.

## Decisions

1. **The app runs entirely on the phone.** There is no server at play time and the app needs no network connection.
   - The questions are bundled in the APK as `content/questions.json`.
   - The game rules (composition, timer, scoring, one attempt per day, resume) move from the API into the mobile app, in `web/projects/mobile/src/app/game`.
   - Progress is stored on the device with Capacitor Preferences.
2. **Dropped from the product:** accounts and sign-in, leaderboards, versus mode, ads, the battle pass, anti-cheat measures, Google Play publishing and its compliance work, analytics, shared per-topic daily trios, and server-authoritative timing. With one player there is nobody to compete with or to cheat.
3. **The PC remains the content studio.** PostgreSQL, the admin app, the content tool and the admin part of the API stay as they are. The player part of the API (guest sign-in, profile, daily endpoints) and its tables are removed.
4. **Which questions ship** (`export` command):
   - every approved question;
   - plus questions nobody has reviewed that have a topic, unless Claude's check flagged them (doubts the answer, ambiguous, time-sensitive or unsuitable for 13+).

   Reviewing a question spoils it for the only player, so review is now optional. The app has a "This question is wrong" button that stops a question from appearing again.
5. **Explanations can be drafted in Claude Code**, using the owner's subscription instead of the paid API: `draft-export` writes questions to a file, Claude Code writes the answers, and `draft-import` applies them through the same checks as `enrich`. A question without an explanation still ships and shows just the correct answer. `enrich` stays as an optional paid path.
6. **Distribution is a GitHub Release.** GitHub Actions builds the APK and signs it with one key kept in the repository's secrets, so each version installs over the last and keeps the progress on the phone. Actions and Releases are free for this public repository. The APK is not published to Google Play.
7. **Tunables move from the `app_config` table into the app**, in `game-config.ts`. They change with an app update.

## Consequences

- Nothing to host, back up or secure, and no running costs.
- Progress exists only on the phone: uninstalling the app or clearing its data deletes it.
- New questions arrive with a new APK.
- The repository is public, so the exported question file and the released APK are public too. Open Trivia DB content is CC BY-SA 4.0, which allows this with attribution; the app shows the credit.
- Android's developer verification, enforced in a few countries since September 2026 and expected worldwide in 2027, may later require the free limited-distribution account or installing over USB with `adb`.

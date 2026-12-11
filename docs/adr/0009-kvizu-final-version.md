# ADR 0009: Name the app Kvizu and close the project

- **Status:** accepted
- **Date:** 2026-12-11

## Context

The features of milestones P1 to M4 are built. The owner wants to finish the project, with Serbian (M5, ADR 0008) as the last addition.

## Decision

- The app is called **Kvizu**.
- There will be no image questions.
- The project ends once Serbian is in.
- Serbian ships with 120 translated questions, 5 for each topic and difficulty, out of 1,985. This changes FR-L4: once the translated questions for a topic and difficulty have all been seen, English ones are asked, so the game doesn't start repeating itself.

## Consequences

- Only the visible name changes. The Android app id stays `com.dailytrivia.app`, so the update installs over the old app and keeps all progress. Code, repository and signing-key names also stay.
- A Serbian player who plays daily will start seeing English questions after a few days. More translations can be added to `web/projects/mobile/public/content/questions.sr.json` without code changes.
- The question set and features stay as they are unless the project is picked up again.

# ADR 0008: Add Serbian

- **Status:** accepted
- **Date:** 2026-12-10

## Context

The PRD listed languages other than English as a non-goal. The owner wants the app to work in Serbian too.

## Decision

Add Serbian in Latin script as milestone M5 (PRD §12.6), after M4. Translate the app text and the question set. Translation is done in Claude Code on the owner's subscription, so it costs nothing extra (ADR 0004).

## Consequences

- Every new piece of app text needs both languages once M5 is built.
- The Serbian question set is smaller than the English one, because some questions don't translate.
- Translations are AI drafts, so some may read oddly or spell foreign names inconsistently.

# ADR 0007: Build the design before the rest of M4

- **Status:** accepted
- **Date:** 2026-12-10

## Context

The look, animations, sounds and owl mascot were planned for M4 Polish (PRD §17.2). The owner asked to start on the design now, before M3.

## Decision

Build the theme, font, mascot, animations, sounds and haptics now. Sounds are synthesized in the app instead of shipped as audio files, and one setting switches both sounds and vibration. The rest of M4 (icon and splash, accessibility options, progress backup) stays where it was.

## Consequences

- Screens added in M3 are built in the finished style.
- No audio assets to license or bundle; changing a sound means changing a few numbers in `core/feedback.service.ts`.

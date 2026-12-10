# ADR 0006: A fun design with sounds and an owl mascot

- **Status:** accepted
- **Date:** 2026-12-10

## Context

The PRD described the look as playful and bright, with micro-animations and haptics in M4. The owner wants the app to feel more like a game: colourful, with animations, sounds and a mascot.

## Decision

The visual and audio rules live in `docs/design.md`. M4 Polish adds short sound effects (with an on/off setting) and an owl mascot, alongside the animations and haptics it already planned. Sounds and mascot art must be free: CC0 or made for the app, bundled offline and credited (ADR 0004).

## Consequences

- One place to check before changing any screen, linked from `AGENTS.md`.
- M4 grows by two items: sound effects with a setting, and mascot art in several poses.
- Every animation needs a reduced-motion version and every sound respects its setting, which adds a little work per effect.

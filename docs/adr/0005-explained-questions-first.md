# ADR 0005: Ask questions with an explanation first

- **Status:** accepted
- **Date:** 2026-12-10

## Context

Only about one question in nine has an explanation, because Open Trivia DB doesn't provide them and they are drafted in batches (ADR 0004). Picking questions at random meant most answers taught nothing.

## Decision

Within a slot's topic and difficulty, the app picks among unseen questions that have an explanation. When none are left it picks any unseen question, then the one seen longest ago (PRD FR-D1).

## Consequences

- Quizzes have explanations from the first update, while more are drafted.
- Questions without one wait until the explained ones run out, so topping up explanations keeps quizzes complete.

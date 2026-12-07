# ADR 0003: Open Trivia DB categories and questions without a topic

- **Status:** accepted
- **Date:** 2026-12-07

## Context

The first import mapped Open Trivia DB categories to the 8 launch topics and left out three that fit none: General Knowledge (469 questions), Mythology (71) and Politics (77). The curator wants them in. Making them new topics was considered and rejected for now:

- Every topic needs a new easy, medium and hard question every day, so 11 topics would raise the daily need from 24 to 33 reviewed questions, permanently (risk R1).
- Mythology has 15 hard questions and Politics 19, so each would run out of dailies in 2-3 weeks.
- General Knowledge overlaps every topic and makes a poor topic for players to pick.

## Decisions

1. **Mythology → Arts & Literature, Politics → History.** Claude's check flags Politics questions that are time-sensitive or culturally narrow.
2. **General Knowledge is imported without a topic.** `questions.topic_id` is now nullable. A question without a topic can be a draft or in review, but **approval requires a topic**, so it can never reach a daily without one.
3. **Claude's topic check assigns it.** For a question without a topic, the enrichment prompt asks for the best-fitting topic, and `collect` applies it and marks it (`ai_review.topicAssigned`), so the reviewer sees "Claude placed this question in X. Check it fits." The curator can also set it in the editor.
4. **Near-duplicates are checked across all topics for these questions**, and questions with a topic are also compared with the ones without, since a General Knowledge question may repeat one from any topic.
5. **Enrichment spreads a batch over topics and difficulties** (round-robin over topic × difficulty, oldest first), so each batch moves every topic toward full easy/medium/hard sets. `--topic` narrows a batch to chosen topics or to `unassigned`.
6. Mythology or Politics can still become topics later, once AI generation (E3) can supply them; topics are data, so the apps need no change for that.

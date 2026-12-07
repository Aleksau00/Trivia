# Daily Trivia — Product Requirements Document

| | |
|---|---|
| **Product** | Daily Trivia (working title — final name TBD) |
| **Version** | 1.1 (reviewed; baseline for the Phase 1 build) |
| **Date** | 7 December 2026 |
| **Owner** | Product owner and solo developer |
| **Platforms** | Android (Google Play) first, iOS later |
| **Stack** | Angular 22 + Ionic 9 + Capacitor 9 · ASP.NET Core (.NET 10) · PostgreSQL |

This PRD comes from a 30-question discovery interview; the decision log is in Appendix A. Where the interview left something open, the PRD states an explicit assumption (§19). Any assumption can be overturned by updating the decision log. Functional requirements carry IDs (e.g. `FR-D3`) so tasks and tests can reference them.

---

## 1. Summary

Daily Trivia turns "learn something new every day" into a two-minute habit. Once per day, every player gets a **Daily Challenge**: 5 timed questions that ramp from easy to hard, drawn **only from topics the player chose**. Every answer reveals a short explanation, so even a wrong answer teaches something.

Scores feed a daily and a weekly leaderboard. Streaks, XP and levels, topic mastery and achievements make long-term progress visible. A limited number of untimed **Practice rounds** let players keep learning without burning out the habit: 3 per day, plus up to 2 more via opt-in rewarded ads. Practice also brings back questions the player previously got wrong.

```
Open app ─► Daily Challenge (5 Q · timed · easy→hard · your topics)
          ─► explanation after every answer ─► score, rank, share card
          ─► streak +1 · XP · topic mastery · achievements
          ─► optional practice (3 free rounds, +2 via rewarded ads)
          ─► local reminder tomorrow ─► repeat
```

---

## 2. Goals, success criteria and non-goals

### 2.1 Product goals
- **G1 — Daily habit:** a ~2-minute session worth returning to every day.
- **G2 — Learning:** every question teaches something, and mistakes come back for review.
- **G3 — Personal:** players only ever see topics they picked.
- **G4 — Visible progress:** streaks, levels, topic mastery and achievements.
- **G5 — Light competition:** daily and weekly leaderboards plus shareable results.
- **G6 — Runnable by one person:** content operations and infrastructure sized for a solo developer.

### 2.2 Phase 1 definition of done ("the app works")
- The complete loop runs end to end on a physical Android device against the local backend: onboarding → daily challenge → practice → stats → leaderboards → share.
- Every MVP feature in §4.2 meets its acceptance criteria.
- At least 14 days of daily trios are scheduled, and each topic has at least 50 approved practice questions (~750 reviewed questions in total).
- Automated tests cover scoring, quiz composition, the streak/freeze/restore logic and the day boundary.
- No P0/P1 bugs are open after a 7-day dogfood period.

### 2.3 Post-launch KPIs (Phase 2 onward)
| KPI | Target |
|---|---|
| D1 / D7 / D30 retention | ≥ 40% / ≥ 20% / ≥ 10% |
| Daily Challenge completion (share of DAU) | ≥ 85% |
| Median current streak of weekly-active players | ≥ 5 days |
| Guests who link a Google account (share of D7-retained players) | ≥ 25% |
| Notification opt-in | ≥ 50% |
| Questions reported as wrong (share of questions served) | < 1% |
| Crash-free users | ≥ 99.5% |

### 2.4 Non-goals for the MVP
- iOS release (the code stays iOS-compatible)
- Web/PWA version
- Languages other than English
- Friends list, versus mode, chat
- Battle pass or any in-app purchase
- Interstitial or banner ads
- Server push (FCM)
- Offline play
- Type-in answers
- User-submitted questions
- Tablet layouts
- Production hosting and Play Store publishing (these are Phase 2)

---

## 3. Users

**Audience:** teens and adults, **13+**.
- The app does not target under-13s, so Google Play's Families Policy and COPPA rules do not apply.
- All content must be suitable for 13+.
- The playful visual style must not look aimed at children, or Google Play may treat the app as appealing to children.

| Persona | Description | Wants |
|---|---|---|
| Casual learner (primary) | Aged 16–45, plays on the commute or over coffee | A quick, satisfying, low-pressure brain workout and a streak worth protecting |
| Competitive regular | Chases perfect scores and rank | Leaderboards, speed, shareable results, and practice to climb the weekly board |
| Curator (internal — you) | Runs the content | A fast import → AI draft → review → schedule workflow, plus report handling |

---

## 4. Release plan and scope

### 4.1 Phases
| Phase | Goal | Timing |
|---|---|---|
| **1 — Build the MVP** | A feature-complete app running end to end locally: API and database on the dev machine, app on an emulator or phone | Target ~3 months (see §17) |
| **2 — Launch readiness** | Hosting, Play Console, compliance, analytics, production ads, closed testing, launch content buffer | After Phase 1, no fixed date |
| **3 — Post-launch** | v1.1 battle pass → v1.2 async friend challenges (+ FCM push) → iOS → more languages | After public launch |

### 4.2 Feature scope
| Area | MVP (Phase 1) | Later |
|---|---|---|
| Daily Challenge | 5 questions, timed, easy→hard, personalized by topic, built from shared per-topic trios | Score normalization if fairness data calls for it |
| Practice | 3 free rounds/day, untimed, +1 per rewarded ad (max +2), mistake review | Premium-pass perk |
| Question formats | Multiple choice (4 options), true/false, image | Type-in answers |
| Learning | Explanation after every answer, report a question | "Learn more" source link in the UI |
| Progression | Streak with freezes and ad restore, XP and levels, topic mastery, 18 achievements | Seasonal rewards (battle pass) |
| Competition | Global daily and weekly leaderboards, spoiler-free share card | Friends leaderboard, async versus (v1.2), real-time versus |
| Accounts | Guest-first, link Google, public name, account deletion | Sign in with Apple (iOS) |
| Monetization | Rewarded ads only (test ad units in Phase 1) | Battle pass (v1.1) |
| Notifications | Local daily reminder and streak-at-risk nudge | FCM push for versus and seasons |
| Content operations | Import, AI enrichment and generation, review queue, scheduler, admin web app | Community submissions |

---

## 5. Core experience

### 5.1 Topics and interests
There are 8 launch topics: **Science · History · Geography · Arts & Literature · Entertainment (film, TV, music, games) · Sports · Nature & Animals · Technology**.

- **FR-T1** Onboarding asks the player to pick topics: at least 1, at most 8. The UI recommends picking 3 or more for variety.
- **FR-T2** Interests can be edited anytime in Settings.
  - A change applies to the next Daily Challenge that hasn't been started: today's if it hasn't started yet, otherwise tomorrow's.
  - It applies to practice immediately.
- **FR-T3** A player never receives a daily or practice question from a topic they have not selected.

### 5.2 Daily Challenge

**Structure.**
- Each player gets 5 questions per local date, in fixed difficulty slots: **S1 Easy · S2 Easy · S3 Medium · S4 Medium · S5 Hard**.
- Each topic has a shared **daily trio** for every date: 1 easy, 1 medium and 1 hard question.
- Every player who has that topic on that date gets the same trio questions.

**FR-D1 — Composition rules (per player, per local date)**

| Topics picked (k) | How the 5 slots are filled |
|---|---|
| k ≥ 5 | 5 distinct topics are drawn from the player's interests (seeded random, favoring the least recently played). Each topic fills one slot with its trio question of that slot's difficulty |
| k = 2–4 | Slots are spread as evenly as possible over all chosen topics, never giving one topic two slots of the same difficulty. This is always possible: k=2 → 3+2, k=3 → 2+2+1, k=4 → 2+1+1+1. Every question comes from the shared trios |
| k = 1 | S1, S3 and S5 come from the topic's trio. S2 (easy) and S4 (medium) are **unshared extras** from that topic's practice-eligible pool, unseen by the player |

- **FR-D2** The server generates the composition the first time the player opens the day's challenge, then persists it. It is deterministic (seeded by player + date), so reopening shows the same set.
- **FR-D3** One attempt per player per local date, with no retries.
- **FR-D4** Questions are delivered one at a time.
  - The correct answer never reaches the client before the player answers.
  - Answer options are shuffled per player.
- **FR-D5** Timer: **20 s per question**, configurable per format.
  - The server starts the clock when it delivers the question and allows 1.5 s of network grace.
  - A timeout counts as a wrong answer.
  - An accessibility **extended-time** option (+50%) prevents timeouts, but the speed bonus is still measured against the standard 20 s.
- **FR-D6** After each answer, the app shows:
  - whether the answer was right or wrong
  - the correct answer
  - a 1–2 sentence explanation
  - a **Report** action

  No timer runs while the explanation is shown; the player taps **Next** to continue.
- **FR-D7** Interruptions:
  - If the app closes while a question is on screen, that question's server clock keeps running. On return, the player continues with the next question, and the expired one scores 0.
  - Questions not yet delivered are unaffected.
  - If the challenge is unfinished when the local date ends, it is finalized as incomplete.
- **FR-D8** Results screen:
  - score and correct count
  - per-question breakdown: difficulty, right/wrong, time
  - XP earned and the streak update
  - provisional rank and percentile
  - achievements unlocked
  - a **Share** button and a call to action to practice

**FR-D9 — Scoring**
- Base points by slot difficulty: **Easy 50 · Medium 100 · Hard 150**, for a base maximum of 450.
- Correct answers earn a speed bonus: `points = base × (1 + 0.5 × max(0, (limit − elapsed) / limit))`, rounded. An instant answer earns +50%; an answer at the buzzer earns +0%.
- Wrong or timed-out answers score 0. **The maximum daily score is 675.**
- Ties are broken by, in order: higher score, then lower total elapsed time over all 5 questions, then earlier completion.

**Acceptance examples**
- A player with {Science, History} gets three questions from one topic (E, M, H) and two from the other (E, M), presented in the order E, E, M, M, H.
- Whenever two players who both have Science each get a Science slot of the same difficulty, they get the same question.
- A timeout on question 2 scores 0, and the quiz moves on to question 3.
- Reopening the app mid-challenge never shows an already-delivered question again with a fresh timer.
- A 5/5 run answered instantly scores 675; a 5/5 run answered at the buzzer scores 450.

### 5.3 Practice rounds
- **FR-P1** Players get 3 free practice rounds per local date.
  - Each round has 5 **untimed** questions, ordered E, E, M, M, H.
  - Questions come from the player's topics: either "My mix" or one chosen topic among their interests.
- **FR-P2** Each opt-in rewarded ad unlocks +1 round, up to +2 per day, for 5 rounds in total. The counters reset at local midnight.
- **FR-P3** Question selection:
  - Up to 2 questions per round are **mistake-review** items that are due. These are questions the player previously got wrong; they come back after 1 → 3 → 7 → 14 days and go into the slot that matches their difficulty.
  - The rest are questions the player hasn't seen.
  - When unseen questions run out, the least recently seen are reused.
- **FR-P4** Practice never serves a question that is scheduled for a future date or is live in any time zone. A daily question becomes practice-eligible only after its date has ended everywhere, which is date D + 1 at 12:00 UTC.
- **FR-P5** Explanations and reporting work as in the Daily Challenge. Practice XP is 5 per correct answer, plus 5 for a perfect round.

### 5.4 Learning layer
- **Explanations** are mandatory for every question: 1–2 sentences, at most 280 characters, saying why the answer is right and adding one memorable fact.
- **Mistake review** (FR-P3): answering a review item correctly moves it to the next interval. After the 14-day step, the item counts as "learned".
- **FR-R1 Report a question:**
  - Reasons: wrong answer, ambiguous, typo, outdated, offensive, image problem, or other, with optional text.
  - A question with 3 or more open reports is hidden from practice until reviewed.
  - A live daily question with reports is flagged for the curator but stays in place for that date.

### 5.5 Day boundary and time zones
- **FR-Z1** A "day" is the player's **local calendar date**, midnight to midnight, in the device's IANA time zone. The zone is stored on the profile and validated by the server.
- **FR-Z2** The server works out the player's current date, and accepts a date only if it currently exists somewhere on Earth (UTC−12 to UTC+14).
- **FR-Z3** The server accepts a time-zone change at most once per 24 h. No date's challenge can be played twice, even after a zone change.
- The Daily Challenge, practice allowance, ad caps and streak days all roll over at local midnight.
- **Accepted trade-off:** players in early time zones see a date's shared trio questions first. Mitigations are in §13.4.

---

## 6. Progression and motivation

### 6.1 Streak
- **FR-S1** A streak day means finishing all 5 questions of that local date's Daily Challenge before local midnight. Practice does not count.
- **FR-S2** **Freezes:**
  - A player holds at most 2.
  - One is earned for every 7 consecutive streak days (days 7, 14, 21 …) and from certain achievements, unless the player is already at the cap.
  - A freeze is used automatically for a missed day.
- **FR-S3** **Restore:**
  - If a day is missed with no freeze available, the streak shows as "broken — restorable" for 48 h after that day ended.
  - Watching a rewarded ad restores it, and the missed day shows as "restored".
  - One restore covers one missed day; two or more consecutive unprotected missed days cannot be restored.
  - Limit: 1 restore per rolling 7 days (tunable).
- **FR-S4** The streak calendar marks each day as played, frozen, restored or missed. The longest streak is kept as a personal record.
- Streak state is evaluated lazily on the player's next request: the server finds missed days, then applies freezes and the restore window. No per-time-zone cron jobs are needed.

### 6.2 XP and levels
| Source | XP |
|---|---|
| Daily Challenge | `round(score / 10)` + 10 for finishing (max 78) |
| Practice round | 5 per correct answer, +5 for a perfect round (max 30) |
| Achievements | 25–150, one-off |

- Level curve: going from level L to L+1 costs **100 × L** XP, so the cumulative XP for level L is 50·L·(L−1).
- A typical daily player earns about 100 XP a day and reaches level 10 in roughly 6–7 weeks.
- In the MVP, levels are prestige only: they show on the profile and leaderboards and unlock nothing.

### 6.3 Topic mastery and stats
- **Per topic**, the app tracks:
  - questions answered
  - accuracy, all-time and over the last 30 days
  - **mastery points:** correct answers weighted Easy 1, Medium 2, Hard 3

  Mastery points map to ranks: **Novice 0 · Apprentice 25 · Adept 75 · Expert 200 · Master 500**. Ranks only go up; accuracy shows the knowledge trend.
- **Stats dashboard:**
  - current and longest streak, freezes held, streak calendar
  - level and XP bar
  - daily score history (last 30 days), average and best score, perfect days
  - total questions answered and accuracy
  - per-topic mastery chart, strongest and weakest topic
  - achievements gallery

### 6.4 Achievements — launch set (18)
| Achievement | Condition | Reward |
|---|---|---|
| First Steps | Finish your first Daily Challenge | 25 XP |
| Perfect Day | Score 5/5 in a Daily Challenge | 50 XP |
| Lightning Round | Score a perfect Daily Challenge in under 30 s total | 100 XP |
| Warming Up | Reach a 3-day streak | 25 XP |
| Week Warrior | Reach a 7-day streak | 50 XP |
| Fortnight | Reach a 14-day streak | 75 XP |
| Monthly Master | Reach a 30-day streak | 100 XP + 1 freeze |
| Centurion | Reach a 100-day streak | 150 XP + 1 freeze |
| Explorer | Answer questions from 5 different topics | 50 XP |
| Specialist | Get 100 correct answers in one topic | 50 XP |
| Hard Hitter | Answer the Hard question correctly 10 times | 50 XP |
| Practice Makes Perfect | Complete 25 practice rounds | 50 XP |
| Lesson Learned | Clear 10 mistake-review items | 50 XP |
| Ice Cold | Have a freeze save your streak | 25 XP |
| Show-off | Share a result 5 times | 25 XP |
| Linked Up | Link a Google account | 50 XP |
| Rising Star | Reach level 10 | 50 XP |
| Veteran | Reach level 25 | 100 XP |

---

## 7. Competition and social

### 7.1 Leaderboards
- **FR-L1 Daily leaderboard** (one per local date):
  - Ranks every player who finished that date's challenge by daily score, using the tiebreakers in FR-D9.
  - It is live during the date and becomes final at D + 1, 12:00 UTC, when the date has ended everywhere.
  - It shows the top 100 plus the player's own rank and percentile.
- **Fairness:**
  - Players get different questions (by topic), but every slot has the same difficulty tier for everyone.
  - The curator monitors per-topic correct rates and recalibrates question difficulty when a topic is consistently easier or harder.
  - If the imbalance persists, the fallback is normalized scoring: points weighted by each question's global correct rate for that date.
- **FR-L2 Weekly leaderboard:**
  - Ranks XP earned from Monday 00:00 UTC to Sunday 23:59 UTC.
  - It counts daily XP plus XP from the 3 free practice rounds.
  - XP from ad-unlocked rounds and from achievements counts toward levels but not toward this board. That way, watching ads (or, later, paying) can't buy rank.
  - It shows the top 100 plus the player's own rank.
- **FR-L3 Display names:**
  - Guests appear under an auto-generated name (e.g. "Curious Otter 4821"); linked accounts use their chosen public name.
  - Names are 3–20 characters, unique and profanity-filtered, and can be changed once every 30 days.
- **FR-L4** Results flagged by the integrity checks (§13.4) are hidden from leaderboards until reviewed.

### 7.2 Share card
- **FR-SH1** After the Daily Challenge, **Share** opens the Android share sheet with a spoiler-free card. The card contains no question text or answers:
```
Daily Trivia · Mon 7 Dec
540 pts · 4/5 · 41s
🟩🟩🟩🟥🟩
E  E  M  M  H
🔥 12-day streak
<store link>
```
- A rendered image version of the card is a stretch goal.

### 7.3 Versus mode — v1.2 design intent (not in MVP)
- **Async friend challenges:** the challenger plays 5 questions. The friend opens a deep link and plays the same 5 later, then both see the comparison.
- **Topic rule:** the challenger picks a topic both players share, or "mixed" from the intersection of their interests.
- **Needs:**
  - invite deep links
  - a lightweight friend relationship
  - FCM push ("You've been challenged", "Results are in")

  No real-time infrastructure is needed. SignalR comes in only if a live mode is added later.
- **MVP impact:** keep the quiz engine generic, with session types daily, practice and (later) challenge. Build no user-to-user relationships yet.

---

## 8. Accounts and identity
- **FR-A1 Guest-first:** on first launch, the app silently creates a guest account. The server issues an ID and tokens, which are stored in Android Keystore-backed secure storage. There is no sign-up wall.
- **FR-A2 Link Google:**
  - Native Google sign-in through Android Credential Manager (Capacitor plugin).
  - The API verifies the Google ID token and upgrades the guest account in place, keeping all progress.
  - If that Google account already belongs to another account, the app offers to switch to it. Accounts are not merged in the MVP.
- **FR-A3 Link prompts:**
  - When: after a 3-day streak, after the first achievement, when opening leaderboards, and in Settings. Never during a quiz.
  - Message: back up your progress and pick your public name.
- **FR-A4** Only linked (non-guest) accounts can join the battle pass (v1.1) and future social features.
- **FR-A5 Account deletion:**
  - Available under Settings → Delete account, with confirmation.
  - Personal data is deleted or anonymized within 30 days.
  - Phase 2 adds a web deletion link, which Google Play requires.
- **FR-A6 Sessions:** short-lived JWT access tokens (15 min) with rotating refresh tokens.
- **Data minimization:** for a linked account, the app stores only the Google subject ID (`sub`), with no email and no Google profile name. The public name is chosen by the player.

---

## 9. Monetization

### 9.1 MVP: rewarded ads only (always opt-in)
| Placement | Reward | Cap |
|---|---|---|
| Practice limit reached | +1 practice round | 2 per day |
| Streak broken (within 48 h) | Restore the streak | 1 per rolling 7 days |

- No interstitials, no banners, and never an ad during the Daily Challenge.
- Ads come from AdMob through a Capacitor plugin:
  - Google UMP handles consent (EEA/UK).
  - The maximum ad content rating is **T**, to fit the 13+ audience.
  - Phase 1 uses test ad units only. Phase 2 adds server-side verification (SSV) of rewards.
- A rewarded "bonus freeze" placement exists in config but is **off by default**, because it would undercut freezes and restores.

### 9.2 v1.1: Battle pass (direction, not yet a spec)
- Seasons last about 6 weeks and have about 30 tiers, unlocked by XP earned during the season.
- **Free track** for linked accounts: cosmetics (avatars, frames, badges) and the occasional freeze.
- **Premium track**, bought per season through Google Play Billing:
  - cosmetics: themes, avatar packs, animated frames
  - convenience perks, e.g. +1 practice round a day or an extra freeze slot
- **Guardrail:** nothing purchasable changes Daily Challenge scoring or weekly leaderboard XP.
- **MVP preparation:** keep a timestamped XP ledger so seasonal XP can be computed later. Build no inventory or store system in the MVP.

---

## 10. Notifications
- **FR-N1** Local notifications only (Capacitor Local Notifications). There is no server push in the MVP.
- **FR-N2** A daily reminder at a time the player chooses (default 19:00 local). It is skipped if today's challenge is already done.
- **FR-N3** A streak-at-risk nudge at 21:00 local, sent when the streak is 2 or more and today's challenge isn't done.
- **FR-N4** The app asks for notification permission (required on Android 13+) after the first finished Daily Challenge, behind a short pre-prompt explaining why. It never asks on first launch.
- **FR-N5** Notifications are rescheduled on app open, after the daily is finished, and when settings change. Scheduling is inexact (no exact-alarm permission).
- The app sends at most 2 notifications per day. The wording rotates and never guilt-trips.

---

## 11. Content system

### 11.1 Question model
| Field | Rule |
|---|---|
| Topic, tags | One of the 8 topics; free-form subtopic tags |
| Type | `multiple_choice` (exactly 4 options) or `true_false`; either may carry an image |
| Difficulty | Authored E/M/H, plus a calibrated difficulty from the observed correct rate |
| Prompt | ≤ 140 characters recommended |
| Options and correct answer | The correct answer is stored and evaluated server-side only |
| Explanation | Required, ≤ 280 characters |
| Source URL | Required for AI-generated or AI-modified questions (fact-check provenance). An explanation drafted by AI alone doesn't count as AI-modified; the reviewer checks it (ADR 0002) |
| Origin and license | `opentdb` (CC BY-SA 4.0), `ai` or `manual`, plus attribution text |
| Image | URL, alt text (required, must not give away the answer), license, author, source |
| Language | `en` (the field exists for future languages) |
| Status | Lifecycle state (§11.2) |
| Stats | Times served, correct rate, average answer time, report count |

**Format rules**
- **Multiple choice:** one correct answer and three plausible distractors. No "all/none of the above".
- **True/false:** unambiguous statements, roughly 50/50 true and false across the bank.
- **Image:** the player must need the image to answer. Images are WebP, at most 200 KB, with a phone-friendly aspect ratio.

### 11.2 Lifecycle
`imported / generated → in review → approved (practice pool) → scheduled (reserved for date D) → live (date D) → practice (after D has ended everywhere) → hidden / archived`

- Scheduled and live questions are never served in practice.
- A daily question is never reused as a daily. After its date, it joins the practice pool.

### 11.3 Content volume — the main operating constraint
- **Shared daily demand:** 8 topics × 3 = **24 new reviewed questions a day**, about 730 a month and 8,800 a year.
- Single-topic extras come from the practice pool, so they add no new demand.
- A player at the daily maximum sees up to 25 practice questions a day. Repeats are fine, since mistake review relies on repetition, but unseen questions are preferred.

| Milestone | Scheduled dailies | Practice pool | Reviewed questions in total |
|---|---|---|---|
| End of Phase 1 (working app) | ≥ 14 days (336) | ≥ 50 per topic (400) | ~750 |
| Public launch (Phase 2) | ≥ 60 days (1,440) | ≥ 150 per topic (1,200) | ~2,650 |
| Steady state | Keep a buffer of ≥ 30 days | Grows with retired dailies | ~170 new per week |

The admin dashboard shows how many days of daily buffer are left per topic, and raises an alert below 14 days.

### 11.4 Content pipeline (offline, run by the developer)
The pipeline is a .NET console tool. It is not part of the mobile app or the API request path.

1. **Import** open datasets, with Open Trivia DB as the seed:
   - decode and normalize the text
   - map source categories to the 8 topics (Mythology → Arts & Literature, Politics → History); General Knowledge arrives without a topic and gets one from Claude's topic check or the curator before approval (ADR 0003)
   - remove duplicates with PostgreSQL `pg_trgm` similarity
   - keep license and attribution
2. **AI enrichment (batched):** for each imported question, Claude returns strict JSON with:
   - an explanation (≤ 280 characters)
   - answer verification: agrees or disagrees, with a reason
   - a difficulty estimate and a topic check
   - quality flags: ambiguous, time-sensitive, culturally narrow, unsuitable for 13+
   - replacements for weak distractors

   The notes are stored with the question as advice for the reviewer (`ai_review`); only an empty explanation is filled in automatically. Batches are tracked in `content_batches`. Implemented in M1 as the content tool's `enrich` and `collect` commands (ADR 0002).
3. **AI generation (batched):** new questions per topic × difficulty × format, in themed batches (e.g. "Geography · rivers · hard · 10 multiple choice"). Each comes with an explanation and a suggested source, and is checked for duplicates against the bank.
4. **Provenance check:** a separate step uses Claude's web search tool to find a reputable source URL and a supporting snippet for every AI-generated or AI-modified question. If no source is found, the question is flagged for manual research or rejected.
5. **Human review** in the admin app: approve, edit or reject each question, with its flags, explanation and source in view. **Nothing reaches players unreviewed.**
6. **Scheduling:** an auto-planner fills daily trios at least 30 days ahead for each topic.
   - It balances calibrated difficulty and subtopics, and avoids near-duplicates within 60 days.
   - The curator can swap any item.

**Claude API usage** (per the Claude API reference, December 2026)
- **Model:** Claude Opus 5.5 (`claude-opus-5-5`) with adaptive thinking. Set `output_config.effort` explicitly for each step, since the model's default is `medium`.
- **Bulk steps** go through the **Message Batches API**, which is asynchronous and costs 50% of the standard price. Results come back in any order, keyed by `custom_id`. Enrichment also has an instant mode for small runs: ordinary requests with Claude Sonnet 5.5 at about the same cost per question (ADR 0002).
- **JSON output** uses structured outputs (`output_config.format` with a JSON schema), and the result is validated again on import.
- **Refusals and errors:** check `stop_reason` (including `refusal`) before parsing. Failed items are retried or routed to manual review.
- **Price reference:** $4 per million input tokens and $20 per million output tokens, halved for batches (check current pricing). Measure the cost per *approved* question on a 50-question pilot, then set a monthly budget cap.
- **Spike in week 1 of E3:** confirm that web search, structured outputs and batches combine as planned. Document citations cannot be combined with `output_config.format`. If the features don't combine, run the provenance checks as regular requests at low concurrency.
- **SDK:** the official Anthropic C# SDK.
- **Credentials on the dev machine:**
  - Run `ant auth login`, which signs in with a Claude Console account (separate from claude.ai). An `ANTHROPIC_API_KEY` environment variable also works.
  - Never commit keys.
  - If Claude Code warns that its own `/login` is expiring or has ended, run `/login` first. Otherwise Claude Code can switch to the `ant` sign-in without asking, which sends the conversation to the Console organization and bills it there.
- **Images are sourced, not generated:**
  - Sources: public-domain flags, Wikimedia Commons (license and attribution per file) and your own photos.
  - AI may draft the question text and alt text for a chosen image.

### 11.5 Licensing and attribution
- Open Trivia DB content is licensed CC BY-SA 4.0 (verify the current terms).
  - Attribution is required.
  - Adapted questions must stay CC BY-SA, so they can never become proprietary.
- Wikimedia images carry per-file licenses. Store the attribution and show it where required.
- Every question and image records its `origin` and `license`. Credits appear under Settings → About.
- Over time, favor AI-assisted, human-reviewed original questions for the proprietary core of the bank. Open Trivia DB is only a seed.

### 11.6 Admin web app (role-protected)
- **Question bank:** filter by topic, difficulty, status, origin and flags. Create and edit questions, and preview them exactly as the app renders them.
- **Import and pipeline runs:** CSV/JSON import and the status of batch jobs.
- **Review queue:** keyboard-friendly approve, edit or reject, with the AI flags and source link visible.
- **Images:** upload, crop, license and attribution, alt text.
- **Schedule:** a calendar of dates × topic trios, a buffer gauge, and swap and replace.
- **Reports queue:** fix, hide or dismiss.
- **Metrics:**
  - per question: correct rate and average time
  - per topic: difficulty drift
  - overall: DAU and daily completion
- **Access:** admin role only. It is a separate Angular web app and is never bundled into the mobile app.

---

## 12. UX and design

### 12.1 Navigation (Ionic tabs)
1. **Today:**
   - streak flame
   - Daily Challenge card: not started, in progress, or done (with score, rank and Share)
   - countdown to the next day
   - practice rounds left and freezes held
2. **Practice:** "My mix" or a topic picker, rounds left, unlock with an ad, and the number of review items due.
3. **Leaderboards:** a Daily / Weekly toggle, with the player's own row pinned.
4. **Profile:** stats dashboard, topic mastery, achievements and settings.

### 12.2 Screen inventory
- **Onboarding:** Splash · Welcome (3 cards) · Topic picker · How it works
- **Quiz:** Question (multiple choice, true/false, image) with timer · Answer reveal and explanation · Report sheet · Results · Share
- **Main tabs:** Practice hub · Leaderboards · Profile and stats · Achievements
- **Settings:** topics, reminders, theme, sound and haptics, reduced motion, extended time, account, privacy and ad consent, about and credits
- **Account:** Link account · Delete account
- **States:** offline and error

### 12.3 Onboarding — first question within 60 seconds
1. Welcome
2. Pick topics
3. One-screen "how the daily works"
4. **Play the first Daily Challenge.** The guest account is created silently in the background.
5. Results
6. Notification pre-prompt and reminder time
7. Home

The prompt to link an account comes later (FR-A3).

### 12.4 Visual direction
- **Playful and bright:** rounded cards, bold type, micro-animations (answer reveal, streak flame, confetti on a perfect day) and haptics on answering.
- **Theme:** Ionic components with a custom theme, in light and dark modes. It follows the system setting by default.
- **Topic colors:** one accent color per topic, used in chips, the mastery chart and the share card.
- **Tone:** energetic, not childish, to match the 13+ positioning.
- **Assets needed:** app icon, splash screen and a small illustration set, from a designer or AI-assisted and then cleaned up.

### 12.5 Accessibility
- WCAG 2.2 AA contrast, support for Android font scaling, and TalkBack labels on every control.
- Right and wrong are never shown by color alone; icons and text accompany them.
- Image questions carry alt text that doesn't reveal the answer.
- A reduced-motion setting turns off confetti and heavy animation.
- An extended-time option (+50%) applies to timed questions (FR-D5).

---

## 13. Technical architecture

### 13.1 Stack (versions checked December 2026)
| Layer | Choice |
|---|---|
| Mobile UI | **Angular 22** (standalone components, signals, zoneless) + **Ionic Framework 9** |
| Native shell | **Capacitor 9**: Android minSdk 26 (Android 8.0), compile/target SDK 37. Since 31 Aug 2026, Google Play requires new apps to target API 36 or higher (see ADR 0001) |
| Admin | Angular 22 web app in the same workspace (shared models and API client) |
| API | **ASP.NET Core on .NET 10 (LTS)**, REST + OpenAPI |
| Database | **PostgreSQL** + EF Core (Npgsql) |
| Auth | Own JWT with rotating refresh tokens; Google ID-token verification when linking |
| Google sign-in | Capacitor plugin using Android Credential Manager, e.g. Capawesome Google Sign-In or Capgo Social Login. Choose one at implementation, after checking maintenance and license |
| Ads | AdMob through a Capacitor AdMob plugin (confirm Capacitor 9 support), with Google UMP consent |
| Notifications and sharing | `@capacitor/local-notifications`, `@capacitor/share` |
| Secure storage | Keystore-backed secure-storage plugin for tokens |
| i18n | Runtime translation library (e.g. Transloco); every UI string externalized |
| Content AI | Claude API (Opus 5.5), called from an offline .NET tool through the official C# SDK |
| Local development | Docker Compose (PostgreSQL), `dotnet run` for the API, and the Android Studio emulator or a USB-connected device |

Pick the newest Angular major that Ionic officially supports; at the time of writing, Ionic 9 supports Angular 18–22. Angular 22 needs Node 24.15 or newer, and Capacitor 9 needs Node 24. Android builds need Android Studio Otter (2025.2.1) or newer. The M0 setup decisions are recorded in `docs/adr/0001-foundations.md`.

### 13.2 Architecture overview
```
[Android app]  Angular 22 + Ionic 9 + Capacitor 9
      │        plugins: AdMob · Local Notifications · Share · Secure Storage · Google Sign-In
      │  HTTPS · REST (OpenAPI-generated client)
      ▼
[ASP.NET Core API]  .NET 10 LTS · modular monolith            ◄── [Admin web app]  Angular 22
      │  Identity · Daily engine · Practice · Scoring & XP · Streaks · Achievements
      │  Leaderboards · Reports · Admin · Background jobs (buffer alerts, cleanup)
      ▼
[PostgreSQL]  +  [Image storage: local disk in dev → blob/S3 in Phase 2]
      ▲
      │  drafts for human review
[Content pipeline]  .NET console tool ──► Claude API (Message Batches, web search)
```

### 13.3 Key technical decisions
- **Server-authoritative game logic.** The server composes quizzes, delivers one question at a time, timestamps delivery and answers, validates answers, and computes score, XP, streaks and achievements. The client only displays results.
- **Modular monolith:** one API and one database, with a module per feature area. Background jobs stay few, because streaks are evaluated lazily (§6.1) and leaderboards are just queries by date and week.
- **Idempotent answer submission:** a retried request never scores twice.
- **Config-driven tunables** (Appendix B), such as the timer, points, caps and the XP curve, live in server config, so they can change without an app release.
- **Contract-first API:** an OpenAPI document generates the TypeScript client used by the mobile and admin apps.
- **Hosting-agnostic:**
  - The API can run in a container (Dockerfile), and image storage sits behind an interface.
  - Phase 2 can pick Azure, a VPS or a container platform without code changes.
- **Online-only play:**
  - Quizzes need a connection.
  - Stats and the last results are cached for offline viewing.
  - The app shows a clear offline state.

### 13.4 Integrity and anti-cheat (MVP level)
- No answers reach the client before submission. Questions arrive one at a time, timing is server-side, and options are shuffled per player.
- Rate limiting per account and per IP (ASP.NET Core rate limiter).
- Anomaly flags hide results from leaderboards until reviewed. Triggers include:
  - a perfect score with a median answer time under 1.5 s
  - many accounts on one device
  - impossible time-zone hops
- **Phase 2:** Play Integrity API attestation (optional) and AdMob server-side verification of rewards.
- **Accepted risks:** answers shared from earlier time zones, and lookups within the 20 s window.

### 13.5 Core data model
| Area | Tables |
|---|---|
| Identity | `users` · `user_profiles` (public name, time zone, interests, settings) · `auth_links` (Google `sub`) · `refresh_tokens` |
| Content | `topics` · `questions` · `question_options` · `images` · `daily_trios` (date, topic, easy/medium/hard question) · `reports` · `content_batches` |
| Play | `daily_attempts` (player, date, slots, score, total time, status) · `practice_rounds` · `answers` (attempt or round, question, chosen option, correct, delivered_at, answered_at, elapsed_ms, points) · `mistake_reviews` (player, question, step, due date) |
| Progression | `streaks` · `streak_days` (date, state) · `xp_ledger` (amount, source, counts_for_weekly, created_at) · `achievements` · `user_achievements` |
| Operations | `ad_rewards` · `admin_users` · `app_config` |

### 13.6 API surface (v1, indicative)
| Area | Endpoints |
|---|---|
| Auth | `POST /auth/guest` · `POST /auth/refresh` · `POST /auth/link/google` · `DELETE /me` |
| Profile | `GET /me` · `PATCH /me` · `PUT /me/interests` · `PUT /me/settings` |
| Daily | `GET /daily/today` · `POST /daily/today/start` · `GET /daily/today/question` · `POST /daily/today/answer` · `GET /daily/{date}/result` |
| Practice | `GET /practice/status` · `POST /practice/rounds` · `GET /practice/rounds/{id}/question` · `POST /practice/rounds/{id}/answer` |
| Rewards | `POST /rewards/claim` (practice round or streak restore) |
| Progress | `GET /me/stats` · `GET /me/streak` · `GET /me/achievements` · `GET /me/history` |
| Leaderboards | `GET /leaderboards/daily/{date}` · `GET /leaderboards/weekly/{isoWeek}` |
| Content | `POST /questions/{id}/reports` |
| Admin | `/admin/questions` · `/admin/review` · `/admin/import` · `/admin/images` · `/admin/schedule` · `/admin/reports` · `/admin/metrics` |

### 13.7 Repository and local environment
```
/                         git monorepo
├─ prd.md                 this document
├─ docs/                  architecture decision records, content style guide
├─ api/                   ASP.NET Core solution (Api, Domain, Infrastructure, Tests) + openapi/
├─ tools/content/         content pipeline console app (E3)
├─ web/                   Angular workspace
│  ├─ projects/mobile     Ionic app
│  ├─ projects/admin      admin web app
│  ├─ projects/shared     models, generated API client, shared UI
│  ├─ android/            Capacitor Android project
│  └─ capacitor.config.ts
└─ docker-compose.yml     PostgreSQL (+ pgAdmin) for local development
```
- **Reaching the local API:** the Android emulator uses `10.0.2.2`; a physical phone uses the PC's LAN IP or a dev tunnel.
- **Google sign-in setup:** needs a Google Cloud project with two OAuth client IDs: a web client ID, and an Android client registered with the debug keystore's SHA-1.
- **Seed data:** a seed script loads topics, achievements, config defaults and a sample question set.

### 13.8 Quality and delivery
- **API tests:** xUnit with Testcontainers against a real PostgreSQL.
- **Property tests:**
  - All 255 possible topic combinations produce a valid E, E, M, M, H quiz.
  - Scores stay within their bounds.
  - Streak, freeze and restore sequences behave correctly.
  - The day boundary holds from UTC−12 to UTC+14, including DST changes.
- **Front end:**
  - Angular unit tests (Vitest)
  - Playwright end-to-end tests for the admin app
  - a manual device checklist before each milestone
- **CI** (e.g. GitHub Actions): on every push, build and test the API and Angular projects and assemble a debug APK. Phase 2 adds a signed AAB and upload to Play's internal track.
- **Environments:** local in Phase 1; staging and production in Phase 2.

---

## 14. Non-functional requirements
| Area | Requirement |
|---|---|
| Performance | Cold start < 3 s on a mid-range Android phone; screen transitions < 300 ms; API p95 < 300 ms on quiz endpoints |
| Media | An image question shows its timer only after the image has loaded; images are WebP ≤ 200 KB |
| Reliability | Answer submission is idempotent; content buffer alert below 14 days; daily composition is deterministic |
| Security | HTTPS (Phase 2); JWT with rotating refresh tokens; Keystore-backed token storage; rate limiting; admin role; no secrets in the repository |
| Privacy | Minimal personal data (Google `sub`, public name, time zone, gameplay); no location or contacts |
| Compatibility | Android 8.0+ (API 26) through current Android (target API 37); portrait phones; tablets get the phone layout |
| Accessibility | See §12.5 |
| Localization | UI strings externalized; locale-aware dates and numbers; questions carry a language field |
| Maintainability | Server-side tunables; feature flags for ads and notifications; OpenAPI contract; architecture decision records for major decisions |

---

## 15. Privacy, compliance and Google Play (Phase 2 checklist)
- [ ] Google Play developer account. A personal account created after 13 Nov 2023 must run a **closed test with at least 12 testers opted in for 14 consecutive days** before it can apply for production access.
- [ ] Target audience declared as 13+, with no under-13 age groups; content rating via the IARC questionnaire.
- [ ] Privacy policy at a public URL.
- [ ] Data safety form covering gameplay data, app identifiers, AdMob, and analytics/crash data.
- [ ] Account deletion both in the app and through a web link.
- [ ] Ads compliance:
  - "contains ads" declaration
  - AdMob maximum ad content rating T
  - UMP consent for EEA/UK, with non-personalized ads when there is no consent
  - conservative handling of players below the local age of digital consent
- [ ] AdMob server-side verification endpoint for rewarded ads.
- [ ] Credits for CC BY-SA content and licensed images.
- [ ] Store listing:
  - 512×512 icon and 1024×500 feature graphic
  - screenshots
  - short and full descriptions
  - a reviewer access note (guest mode, no login needed)
- [ ] Target API level as Play currently requires (API 36 for new apps since 31 Aug 2026).
- [ ] Analytics and crash reporting (Firebase Analytics + Crashlytics assumed), disclosed in the Data safety form.
- [ ] Hosting chosen and deployed, with backups, monitoring and alerts.
- [ ] Launch content buffer in place (§11.3).

---

## 16. Analytics event plan (instrument in Phase 2)
| Area | Events |
|---|---|
| Onboarding | `onboarding_completed {topics_count}` |
| Daily | `daily_started` · `daily_completed {score, correct, total_time}` |
| Answers | `question_answered {mode, type, difficulty, correct, elapsed}` |
| Practice | `practice_round_completed {unlocked_by_ad}` |
| Ads | `ad_offered` / `ad_completed` / `reward_granted {placement}` |
| Streaks | `streak_extended` / `streak_frozen` / `streak_broken` / `streak_restored` |
| Engagement | `achievement_unlocked {id}` · `share_tapped` · `leaderboard_viewed {type}` |
| Accounts | `link_prompt_shown` / `account_linked` |
| Notifications | `notification_permission {granted}` · `notification_opened {type}` |
| Content | `question_reported {reason}` |

---

## 17. Scope of work (job volume)

### 17.1 Epics and estimates
Estimates are focused developer-days for one developer working with AI coding assistance. Content review time is listed separately (§17.4).

| # | Epic | Scope | Days |
|---|---|---|---|
| E0 | Foundations | Monorepo; Angular + Ionic + Capacitor Android shell; .NET 10 API skeleton; PostgreSQL in Docker; EF migrations; OpenAPI client generation; CI; seed data | 3–5 |
| E1 | Identity and accounts | Guest accounts; JWT and refresh tokens; secure storage; Google linking (Credential Manager, OAuth client setup); public names and profanity filter; account deletion | 5–7 |
| E2 | Content model and admin | Schema; admin auth; question CRUD; CSV/JSON import; review queue; images (upload, license, alt text); reports queue; schedule calendar and buffer gauge | 8–11 |
| E3 | Content pipeline | Open Trivia DB import and topic mapping; duplicate detection; Claude batch enrichment and generation; provenance check; API spike; first ~750 reviewed questions | 5–7 |
| E4 | Daily engine | Trio scheduler; per-player composition (k = 1…8); local-date logic and time-zone validation; one-at-a-time delivery; server timer; scoring; finalization | 7–9 |
| E5 | Quiz UI | Question screens (multiple choice, true/false, image); timer; answer reveal and explanation; report sheet; results; share card; resume after interruption | 7–9 |
| E6 | Practice | Allowance and reset; question selection (unseen + mistake review); untimed flow; ad unlock | 3–5 |
| E7 | Progression | XP ledger and levels; streaks, freezes and restore; achievement engine with the launch set; topic mastery | 7–9 |
| E8 | Stats and profile UI | Dashboard; streak calendar; mastery chart; history; achievements gallery | 4–6 |
| E9 | Leaderboards | Daily (per date) and weekly XP boards; ranks and percentiles; names; anomaly flags; UI | 4–6 |
| E10 | Notifications | Local reminders; streak-at-risk; permission flow; settings | 2–3 |
| E11 | Ads and consent | AdMob rewarded ads (test units); UMP consent; caps; reward claim | 2–4 |
| E12 | Onboarding and settings | Welcome; topic picker; how-to; settings screens; about and credits | 3–4 |
| E13 | Visual design and polish | Theme; light/dark; animations and haptics; icon and splash; empty, error and offline states; i18n extraction | 5–7 |
| E14 | QA and hardening | Test suites; device testing; accessibility pass; performance; bug-fix buffer | 6–9 |
| | **Total** | | **71–101** |

**Reality check:**
- Three months of full-time work is about 60–65 developer-days, but the full MVP scope is **71–101 days**.
- A 3-month Phase 1 therefore needs the low end of every estimate plus the cut-line in §17.3. Plan for **3–4.5 months full-time**.
- At part-time pace (~20 h/week), expect roughly 7–10 months.

### 17.2 Milestones (13-week plan)
| Week | Milestone | Exit criteria |
|---|---|---|
| 1 | **M0 Foundations** | The app shell on a device talks to the local API; migrations run; CI is green |
| 2–4 | **M1 Playable daily** | Admin CRUD and import; ≥ 100 reviewed questions; daily engine and quiz UI (multiple choice and true/false) with explanations and results; guest accounts |
| 5–7 | **M2 Habit loop** | Streaks and freezes; XP and levels; practice with allowance and mistake review; onboarding and topic picker; local notifications; image questions |
| 8–10 | **M3 Progress and competition** | Stats dashboard and mastery; achievements; daily and weekly leaderboards; share card; Google linking; rewarded ads (test) with streak restore |
| 11–13 | **M4 Feature-complete** | Theme and polish; accessibility; integrity checks; test suites; ≥ 750 reviewed questions; a 7-day dogfood with no open P0/P1 bugs |

**Week-9 checkpoint:** if M3 is at risk, apply the cut-line.

### 17.3 Cut-line: what slips to v1.0.1 first if behind
1. **Image questions:** launch with multiple choice and true/false only. Saves 2–3 days plus image sourcing.
2. **Weekly leaderboard:** keep only the daily board. Saves 1–2 days.
3. **Achievements:** launch with 8 instead of 18. Saves 1–2 days.
4. **Topic mastery chart:** show an accuracy list instead. Saves ~1 day.
5. **Spaced mistake review:** offer a simple "retry your mistakes" round instead. Saves ~1 day.

### 17.4 Content review effort (on top of development)
| Stage | Volume | Review time (~1 min per question) |
|---|---|---|
| End of Phase 1 | ~750 questions | ~13 h |
| Public launch | ~1,900 more questions | ~32 h |
| Steady state | ~170 per week | ~3 h per week, indefinitely |

---

## 18. Risks and mitigations
| # | Risk | Impact | Mitigation |
|---|---|---|---|
| R1 | Content throughput: 24 reviewed questions a day, indefinitely | High | Batch pipeline; a weekly ~3 h review block; a buffer of at least 30 days with alerts. Fallbacks: fewer active topics, or recycle dailies after a cooldown of 12 months or more |
| R2 | Factual errors in AI-assisted content | High | Mandatory human review; a source URL for every AI question; an answer-verification step; player reports with auto-hide |
| R3 | Scope versus ~3 months solo (71–101 developer-days) | High | Phases, the cut-line, AI-assisted development, server-side tunables |
| R4 | Leaderboard fairness with personalized dailies | Medium | Equal difficulty slots; difficulty recalibrated from observed correct rates; normalized scoring as a fallback |
| R5 | Cheating: answers shared across time zones, lookups, modified clients | Medium | Server timing; one question at a time; anomaly flags; Play Integrity in Phase 2 |
| R6 | Guest progress lost on uninstall or cleared data | Medium | Well-timed link prompts; "back up your progress" messaging |
| R7 | Licensing: CC BY-SA share-alike and image licenses | Medium | License tracked per item; credits screen; gradual shift toward original content |
| R8 | Play policy and compliance: 13+ ads, Data safety, deletion, closed test | Medium | Phase 2 checklist; start the closed test early |
| R9 | Low revenue from rewarded-only ads | Low (accepted) | The battle pass (v1.1) is the main monetization |
| R10 | Capacitor plugin maintenance (Google sign-in, AdMob) | Low–Medium | Choose actively maintained plugins; wrap them behind app services |
| R11 | A 5-question daily feels too short | Low | Practice rounds; quiz length is configurable on the server |

---

## 19. Assumptions (made where the interview left gaps)
1. **Working title:** "Daily Trivia". The final name and branding are open (O1).
2. **3-month target:** the ~3 months from Q3 cover Phase 1, a feature-complete app running locally on a device. They do not cover a store release, in line with Q30 ("make the app work first"). Publishing has no fixed date.
3. **Full-time pace** (~5 days a week) underlies all estimates; scale them for part-time work (§17.1).
4. **Stack versions** as in §13.1: Angular 22, Ionic 9, Capacitor 9, .NET 10 LTS, and PostgreSQL 18 with EF Core 10.
5. **Local-first development:**
   - PostgreSQL runs in Docker.
   - Images live on local disk behind a storage interface.
   - The API can run in a container.

   Hosting is chosen in Phase 2 (O2).
6. **Online-only play** with a server-authoritative engine; there is no offline mode in the MVP.
7. **Launch topics:** the 8 listed in §5.1.
8. **Timer:** 20 s for every format (confirmed in review, R1), with 1.5 s of grace. The explanation screen is untimed, and an extended-time accessibility option exists.
9. **Scoring formula:** as in FR-D9, with a speed bonus of up to +50%, a maximum of 675, and the stated tiebreakers.
10. **Practice rounds:** 5 untimed questions, ordered easy→hard, from the player's own topics only.
11. **Mistake review:** intervals of 1/3/7/14 days, with at most 2 review items per practice round.
12. **XP and levels:** values and level curve as in §6.2. Levels are cosmetic in the MVP.
13. **Freeze grants:**
    - +1 per 7 streak days, plus one each from the Monthly Master and Centurion achievements.
    - At most 2 held at a time, used automatically.
14. **Ad streak restore:** at most 1 per rolling 7 days, covering a single missed day (confirmed in review, R2).
15. **Rewarded "bonus freeze":** the placement exists in config but is off by default.
16. **Weekly board:** counts daily XP plus XP from the 3 free practice rounds only (confirmed in review, R3), and resets Monday 00:00 UTC.
17. **Daily boards:** grouped by local date and final at D + 1, 12:00 UTC.
18. **Guests on leaderboards** appear under generated names; linking an account lets the player choose a public name.
19. **Notification defaults:**
    - reminder at 19:00
    - streak-at-risk at 21:00, when the streak is 2 or more
    - at most 2 per day, with inexact scheduling
20. **Share card:** text and emoji; an image card is a stretch goal.
21. **Admin web app:** a separate Angular app behind an admin role handles review and scheduling. The interview didn't cover it, but the content workflow requires it.
22. **Content pipeline:**
    - Uses Claude Opus 5.5 through Message Batches with structured outputs.
    - A human reviews every question before release.
    - Images are sourced rather than generated.
23. **No recycled dailies:** a question is never reused as a daily; after its date it becomes a practice question.
24. **Single-topic extras** come from that topic's practice-eligible pool and are unseen by the player.
25. **Data minimization:** a linked account stores only the Google `sub`, with no email or Google profile name.
26. **Analytics and crash reporting** (Firebase Analytics + Crashlytics) are added in Phase 2.
27. **Battle pass:** §9.2 is a direction, not a spec. Pricing, tiers and rewards are decided before v1.1.
28. **English-only content** at launch, with UI strings externalized (Q16).
29. **Layout:** portrait-only on phones.
30. **Repository:** a git monorepo with the layout in §13.7.

---

## 20. Open questions (deliberately deferred)
| # | Question | Decide by |
|---|---|---|
| O1 | App name and branding | Before the Phase 2 store listing |
| O2 | Hosting provider and region (Azure, VPS + Docker, or container PaaS) | Start of Phase 2 |
| O3 | Play developer account type (personal or organization) | Start of Phase 2 |
| O4 | Battle pass pricing, tiers, rewards and season length | Before v1.1 |
| O5 | Versus details (friend model, topic rule, rewards) | Before v1.2 |
| O6 | Whether to normalize daily scores by topic difficulty | After ~4 weeks of live data |
| O7 | iOS timeline and Sign in with Apple | After the Android launch |
| O8 | Additional languages | After retention targets are met |
| O9 | Monthly budget cap for the Claude API | After the 50-question pilot in E3 |

---

## Appendix A — Decision log (discovery interview)
| # | Topic | Decision |
|---|---|---|
| Q1 | Audience | Teens and adults 13+ |
| Q2 | Team | Solo developer with AI tools |
| Q3 | Timeline | ~3 months, scoped to Phase 1 (see assumption 2) |
| Q4 | Platforms | Android now, iOS later; keep the code iOS-compatible |
| Q5 | Daily limit model | One ranked Daily Challenge plus limited practice rounds |
| Q6 | Quiz length | 5 questions per round |
| Q7 | Question formats | Multiple choice, true/false, image |
| Q8 | Timer | Timed only in the ranked daily; practice is untimed |
| Q9 | Question source | Open datasets + AI drafting + human review |
| Q10 | Categories | Interests are chosen at onboarding, and the daily uses only those topics. Each topic gets its own daily questions; practice focuses on interests |
| Q11 | Difficulty | Easy→hard ramp (E, E, M, M, H) |
| Q12 | Learning | Explanation after every answer |
| Q13 | Topics | 8 topics, minimum 1 pick |
| Q14 | Daily supply | A shared easy/medium/hard trio per topic per day, built in batches; used dailies join the practice pool |
| Q15 | Day boundary | Local midnight |
| Q16 | Language | English, i18n-ready |
| Q17 | Single-topic gap | Trio + 2 unshared extras |
| Q18 | Progression | Streak, XP and levels, topic mastery, achievements |
| Q19 | Scoring | Difficulty-weighted (50/100/150) plus a speed bonus |
| Q20 | Leaderboards | Global daily (score) and weekly (XP) boards |
| Q21 | Streak rules | Up to 2 freezes, plus a 48 h restore via rewarded ad |
| Q22 | Social | Spoiler-free share card |
| Q23 | Versus (post-MVP) | Async friend challenges |
| Q24 | Accounts | Guest first; link Google to back up progress and pick a public name. Linked accounts unlock the battle pass later |
| Q25 | Ads | Rewarded only |
| Q26 | Battle pass | Post-MVP (v1.1), with free and premium tracks |
| Q27 | Notifications | Local reminders (daily + streak-at-risk) |
| Q28 | Look and feel | Playful custom theme on Ionic, light + dark |
| Q29 | Practice allowance | 3 free a day, +1 per rewarded ad (max +2) |
| Q30 | Hosting | Deferred: build and run the app first, publish later |
| R1 | Daily timer (review) | Confirmed: 20 s per question for every format |
| R2 | Streak restore cap (review) | Confirmed: 1 ad restore per rolling 7 days, covering one missed day |
| R3 | Ad-unlocked practice XP (review) | Confirmed: counts toward levels, excluded from the weekly leaderboard |
| R4 | Scope versus timeline (review) | Confirmed: keep the full MVP scope; plan 3–4.5 months full-time, with the cut-line and week-9 checkpoint |

## Appendix B — Tunable defaults (server config)
| Key | Default |
|---|---|
| `daily.slots` | E, E, M, M, H |
| `daily.timer_seconds` | 20 |
| `daily.grace_seconds` | 1.5 |
| `daily.extended_time_factor` | 1.5 |
| `scoring.base_points` | E 50 / M 100 / H 150 |
| `scoring.speed_bonus_max` | 0.5 |
| `practice.free_rounds` | 3 |
| `practice.max_ad_rounds` | 2 |
| `practice.max_review_items` | 2 |
| `review.intervals_days` | 1, 3, 7, 14 |
| `streak.freeze_cap` | 2 |
| `streak.freeze_every_days` | 7 |
| `streak.restore_window_hours` | 48 |
| `streak.restores_per_7_days` | 1 |
| `ads.bonus_freeze_enabled` | false |
| `xp.practice_per_correct` | 5 |
| `xp.level_step` | 100 |
| `reports.auto_hide_threshold` | 3 |
| `notifications.reminder_default` | 19:00 |
| `notifications.at_risk_time` | 21:00 |
| `content.buffer_alert_days` | 14 |
| `content.schedule_ahead_days` | 30 |

## Appendix C — Glossary
| Term | Meaning |
|---|---|
| Daily Challenge | The once-a-day, timed, ranked 5-question quiz |
| Trio | A topic's shared easy, medium and hard questions for one date |
| Slot | One of the 5 positions in a quiz, each with a fixed difficulty |
| Extras | Unshared questions that fill S2 and S4 for single-topic players |
| Practice round | An untimed 5-question round, limited per day |
| Freeze | An item that automatically protects one missed streak day |
| Restore | A rewarded-ad action that repairs a broken streak within 48 h |
| Local date | The player's calendar date in their own time zone |
| Practice-eligible | Approved, and neither scheduled nor live as a daily question |

## Appendix D — References (checked December 2026)
- Google Play target API level requirements — https://support.google.com/googleplay/android-developer/answer/11926878
- Google Play app testing requirements for new personal developer accounts — https://support.google.com/googleplay/android-developer/answer/14151465
- Capacitor 9 upgrade guide — https://capacitorjs.com/docs/updating/9-0
- Ionic Framework support policy (v9, Angular support) — https://ionicframework.com/docs/intro/support
- Angular release schedule — https://angular.dev/reference/releases
- Google sign-in with Capacitor via Credential Manager — https://capawesome.io/blog/how-to-sign-in-with-google-using-capacitor/

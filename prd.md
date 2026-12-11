# Kvizu — Product Requirements Document

| | |
|---|---|
| **Product** | Kvizu |
| **Version** | 2.0 (a personal, offline app; see ADR 0004) |
| **Date** | 10 December 2026 |
| **Owner** | One person, who is also the only player |
| **Platform** | Android, installed from an APK file |
| **Stack** | Angular 22 + Ionic 9 + Capacitor 9 on the phone · .NET 10 and PostgreSQL on the PC, for content only |

**The project was closed on 11 December 2026 (ADR 0009).** Milestones P1 to M5 are built. The Serbian question set covers 1,983 of the 1,985 questions.

Version 1.1 described a public product with a server, accounts, leaderboards and ads. Version 2.0 replaces it with an app for its owner's phone that costs nothing to run. Section numbers are unchanged so existing references still work; removed sections say so. Functional requirements carry IDs (e.g. `FR-D3`) so tasks and tests can reference them. IDs of removed requirements are not reused.

---

## 1. Summary

Kvizu turns "learn something new every day" into a two-minute habit. Once per day the app offers a **Daily Challenge**: 5 timed questions that ramp from easy to hard, drawn **only from the topics you chose**. Every answer reveals a short explanation where one exists, so even a wrong answer teaches something.

The app works **entirely on the phone**: the questions ship inside it, progress is stored on the device, and it needs no network, account or server.

```
Open app ─► Daily Challenge (5 Q · timed · easy→hard · your topics)
          ─► explanation after every answer ─► score
          ─► streak +1 · XP · topic mastery · achievements      (later milestones)
          ─► optional practice                                   (later milestone)
          ─► local reminder tomorrow ─► repeat
```

---

## 2. Goals, success criteria and non-goals

### 2.1 Goals
- **G1 — Daily habit:** a ~2-minute quiz worth opening every day.
- **G2 — Learning:** questions teach something, and mistakes come back for review.
- **G3 — Personal:** only topics you picked.
- **G4 — Visible progress:** streaks, levels, topic mastery and achievements.
- **G5 — Free:** no hosting, store fees, ads or paid services, ever.

### 2.2 Definition of done for "it's on my phone" (milestone P1)
- An APK downloaded from the repository's GitHub Releases installs on the owner's phone.
- Onboarding → Daily Challenge → results works with airplane mode on.
- Installing a newer APK over it keeps all progress.
- Automated tests cover composition, scoring, resume after interruption and the day rollover.

### 2.3 KPIs
Removed: there is one player.

### 2.4 Non-goals
- A server, accounts, sign-in or cloud sync
- Leaderboards, versus mode or any social feature
- Ads, in-app purchases or a battle pass
- Google Play (or any store) publishing
- Anti-cheat measures
- Analytics or crash reporting
- iOS, web release, tablet layouts, languages other than English and Serbian
- Type-in answers, user-submitted questions

---

## 3. Users

One user: the owner. They play on their phone, and use their PC to refresh the question set now and then.

Because the player is also the curator, **reviewing a question spoils it**. Nothing may require reading questions before playing them.

---

## 4. Release plan and scope

### 4.1 Phases
| Milestone | Goal |
|---|---|
| **P1 — On your phone** | The Daily Challenge runs offline from an installed APK |
| **M2 — Habit loop** | Streaks, XP and levels, practice with mistake review, reminders |
| **M3 — Progress** | Stats, topic mastery, achievements, share card |
| **M4 — Polish** | Look and feel, accessibility, progress backup |
| **M5 — Serbian** | The app and its questions in Serbian as well as English |

### 4.2 Feature scope
| Area | Planned | Not planned |
|---|---|---|
| Daily Challenge | 5 questions, timed, easy→hard, from your topics | |
| Practice | Untimed rounds with mistake review (M2) | Daily limits |
| Question formats | Multiple choice, true/false | Image questions (ADR 0009) |
| Learning | Explanation after every answer, "This question is wrong" | |
| Progression | Streak with freezes, XP and levels, topic mastery, achievements (M2–M3) | |
| Sharing | Spoiler-free text card (M3) | Leaderboards, versus |
| Notifications | Local daily reminder and streak-at-risk nudge (M2) | Server push |
| Content | Open Trivia DB import, explanations drafted by Claude, optional review, export into the app | Scheduling, player reports |
| Languages | English and Serbian in Latin script (M5) | Serbian Cyrillic (could be added later), other languages |

---

## 5. Core experience

### 5.1 Topics and interests
There are 8 topics: **Science · History · Geography · Arts & Literature · Entertainment (film, TV, music, games) · Sports · Nature & Animals · Technology**.

- **FR-T1** On first launch the app asks you to pick topics: at least 1, at most 8. It recommends 3 or more for variety.
- **FR-T2** Topics can be changed anytime from Profile. A change applies to the next Daily Challenge that hasn't been started.
- **FR-T3** You never get a daily or practice question from a topic you haven't selected.

### 5.2 Daily Challenge

**Structure.** 5 questions per local date, in fixed difficulty slots: **S1 Easy · S2 Easy · S3 Medium · S4 Medium · S5 Hard**.

**FR-D1 — Composition**

| Topics picked (k) | How the 5 slots are filled |
|---|---|
| k ≥ 5 | 5 different topics, one slot each |
| k = 2–4 | Slots are spread as evenly as possible, never giving one topic two slots of the same difficulty (k=2 → 3+2, k=3 → 2+2+1, k=4 → 2+1+1+1) |
| k = 1 | All 5 from that topic |

Which topics are used, and which gets the extra slots, is random from day to day. Each slot gets a random question of its topic and difficulty that you haven't had, and one with an explanation as long as any are left (ADR 0005). When you've had them all, you get the one you saw longest ago. If a topic has no usable question at that difficulty, another of your topics fills the slot.

- **FR-D2** The app composes the challenge when you first start it that day and saves it, so reopening shows the same questions.
- **FR-D3** One attempt per local date, with no retries.
- **FR-D4** Questions appear one at a time. Multiple-choice options are shuffled; True/False keeps its order.
- **FR-D5** Timer: **20 s per question**. The clock starts when the question appears, and a timeout counts as a wrong answer. An **extended-time** option (+50%) arrives in M4; the speed bonus is still measured against 20 s.
- **FR-D6** After each answer, the app shows:
  - whether it was right or wrong
  - the correct answer
  - the explanation, if the question has one
  - a **This question is wrong** action (FR-R1)

  No timer runs here; you tap **Next** to continue.
- **FR-D7** Interruptions:
  - If the app closes while a question is on screen, that question's clock keeps running. If it ran out, it scores 0 and you continue with the next one.
  - Questions you haven't seen yet are unaffected.
  - A challenge still unfinished when the date ends is closed as incomplete.
- **FR-D8** Results screen: score, correct count, and per question the difficulty, right/wrong, time and correct answer. Streak, XP, achievements and Share join it in M2–M3.

**FR-D9 — Scoring**
- Base points: **Easy 50 · Medium 100 · Hard 150**, for a base maximum of 450.
- Correct answers earn a speed bonus: `points = base × (1 + 0.5 × max(0, (limit − elapsed) / limit))`, rounded. An instant answer earns +50%; an answer at the buzzer earns +0%.
- Wrong or timed-out answers score 0. **The maximum daily score is 675.**

**Acceptance examples**
- With {Science, History}, three questions come from one topic (E, M, H) and two from the other (E, M), in the order E, E, M, M, H.
- A timeout on question 2 scores 0, and the quiz moves on to question 3.
- Closing and reopening mid-challenge never gives a question already shown a fresh timer.
- A 5/5 run answered instantly scores 675; a 5/5 run answered at the buzzer scores 450.
- A question you had yesterday doesn't come back while unseen ones remain.

### 5.3 Practice rounds (M2)
- **FR-P1** A round is 5 **untimed** questions, ordered E, E, M, M, H, from "My mix" or one of your topics. There is no limit on rounds.
- **FR-P3** Selection:
  - Up to 2 questions per round are **mistake-review** items that are due: questions you got wrong come back after 1 → 3 → 7 → 14 days.
  - A review item takes a slot of its own difficulty; the longest overdue go first, and any that don't fit wait for a later round.
  - The rest are questions you haven't had, explained ones first as in the daily (ADR 0005); when those run out, the least recently seen. Practice never asks a question from today's unfinished Daily Challenge.
- **FR-P5** Explanations and "This question is wrong" work as in the Daily Challenge. Practice XP is 5 per correct answer, plus 5 for a perfect round. The XP is shown after the round and saved, so levels (§6.2) can count it when they arrive.
- **FR-P6** A round you leave is kept, and the Practice tab offers to continue it. Starting a new round replaces it.

### 5.4 Learning layer
- **Explanations** are 1–2 sentences, at most 280 characters, saying why the answer is right and adding one memorable fact. They are drafted by Claude (§11.4). A question without one still plays and shows just the correct answer.
- **Mistake review** (FR-P3): answering a review item correctly moves it to the next interval. After the 14-day step it counts as learned. A wrong or timed-out answer, in the Daily Challenge or in practice, adds the question or starts it again at 1 day. Wrong answers saved before this feature existed are included.
- **FR-R1 This question is wrong:** one tap hides the question so it never comes back. Profile lists hidden questions, so they can be fixed or removed on the PC.

### 5.5 Day boundary
- **FR-Z1** A "day" is the phone's local calendar date, midnight to midnight. The Daily Challenge and streak days roll over at local midnight.
- Changing the phone's clock can replay a day. That's accepted: it's your own app.

---

## 6. Progression and motivation (M2–M3)

### 6.1 Streak
- **FR-S1** A streak day means finishing all 5 questions of that date's Daily Challenge. Practice does not count.
- **FR-S2** **Freezes:** you hold at most 2, earn one for every 7 consecutive streak days (and from some achievements), and one is used automatically for a missed day.
- **FR-S4** The streak calendar marks each day as played, frozen or missed. The longest streak is kept as a record.

### 6.2 XP and levels
| Source | XP |
|---|---|
| Daily Challenge | `round(score / 10)` + 10 for finishing (max 78) |
| Practice round | 5 per correct answer, +5 for a perfect round (max 30) |
| Achievements | 25–150, one-off |

Going from level L to L+1 costs **100 × L** XP, so the cumulative XP for level L is 50·L·(L−1). Levels unlock nothing.

### 6.3 Topic mastery and stats
- **Per topic:** questions answered, accuracy (all-time and last 30 days) and **mastery points** (correct answers weighted Easy 1, Medium 2, Hard 3). Ranks: **Novice 0 · Apprentice 25 · Adept 75 · Expert 200 · Master 500**. Ranks only go up.
- **Dashboard:** current and longest streak, freezes, streak calendar, level and XP, daily score history (30 days), average and best score, perfect days, total answered and accuracy, mastery per topic, achievements.

### 6.4 Achievements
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
| Rising Star | Reach level 10 | 50 XP |
| Veteran | Reach level 25 | 100 XP |

---

## 7. Sharing

### 7.1 Leaderboards
Removed: there is one player.

### 7.2 Share card (M3)
- **FR-SH1** After the Daily Challenge, **Share** opens the Android share sheet with a spoiler-free text card, with no question text or answers:
```
Kvizu · Thu 10 Dec
540 pts · 4/5 · 41s
🟩🟩🟩🟥🟩
E  E  M  M  H
🔥 12-day streak
```

### 7.3 Versus mode
Removed.

---

## 8. Accounts and identity
Removed: the app has no accounts. Progress lives on the phone.

---

## 9. Monetization
Removed: the app is free and has no ads.

---

## 10. Notifications (M2)
- **FR-N1** Local notifications only (Capacitor Local Notifications).
- **FR-N2** A daily reminder at a time you choose (default 19:00), skipped if today's challenge is done.
- **FR-N3** A streak-at-risk nudge at 21:00 when the streak is 2 or more and today's challenge isn't done.
- **FR-N4** The app asks for notification permission after the first finished challenge, not on first launch.
- **FR-N5** Notifications are rescheduled on app open, after the daily, and when settings change. Scheduling is inexact. At most 2 a day. Reminders are scheduled 14 days ahead, so they stop if the app isn't opened for two weeks.

---

## 11. Content system

Questions are managed on the PC and shipped inside the app. The PC is needed only to change the question set.

### 11.1 Question model
| Field | Rule |
|---|---|
| Topic | One of the 8 topics |
| Type | `multiple_choice` (exactly 4 options) or `true_false` |
| Difficulty | Easy, Medium or Hard |
| Prompt | ≤ 300 characters |
| Options and correct answer | Exactly one correct option |
| Explanation | ≤ 280 characters; may be empty |
| Source URL | Optional |
| Origin and license | `opentdb` (CC BY-SA 4.0), `ai` or `manual`, plus attribution text |
| Status | Draft, in review, approved, hidden or archived (§11.2) |

Multiple choice has one correct answer and three plausible wrong ones, with no "all/none of the above". True/false statements are unambiguous.

### 11.2 Which questions ship
A question is included in the app when it has a topic and is either:
- **approved**, or
- **unreviewed** (draft or in review) and Claude's check, if it has had one, didn't doubt the answer or flag it as ambiguous, time-sensitive or unsuitable for 13+.

Archived and hidden questions never ship.

### 11.3 Content volume
The M1 import holds about 2,260 questions, or more than a year of dailies before anything repeats. A new import tops it up whenever wanted.

### 11.4 Content pipeline (on the PC)
A .NET console tool; each step is one command.

1. **Import** from Open Trivia DB (`import-opentdb`): decode and normalize the text, map its categories to the 8 topics (Mythology → Arts & Literature, Politics → History; General Knowledge arrives without a topic, ADR 0003), remove duplicates with PostgreSQL `pg_trgm` similarity, and keep license and attribution.
2. **Draft explanations (optional).** For each question Claude writes an explanation, checks the marked answer, estimates difficulty, assigns a missing topic, flags quality problems and suggests replacements for weak wrong options. The notes are stored with the question (`ai_review`); only an empty explanation or topic is filled in. Two ways to run it:
   - **In Claude Code, on a Claude subscription (the default, no extra cost):** `draft-export` writes a batch of questions to a file, Claude Code writes its answers to another, and `draft-import` applies them with the same validation as below (ADR 0004).
   - **Through the Claude API, which costs money:** `enrich` and `collect` (ADR 0002). Batches use Claude Opus 5.5 at half price; `enrich --now` uses Claude Sonnet 5.5 for results within minutes. Both use structured outputs, check `stop_reason` before parsing and confirm the estimated cost first. Credentials come from `ant auth login`, `ANTHROPIC_API_KEY` or the `Anthropic:ApiKey` user secret, and are never committed.
3. **Review (optional)** in the admin app: approve, edit or reject. Skipping it keeps the quiz unspoiled.
4. **Export** (`export`): writes every shippable question (§11.2) to `web/projects/mobile/public/content/questions.json`, which is committed.
5. **Release** (§15): pushing builds a new APK.

### 11.5 Licensing and attribution
Open Trivia DB content is licensed CC BY-SA 4.0. Attribution is required and adapted questions stay CC BY-SA. Every question records its origin and license, and the app shows the credit under Profile.

### 11.6 Admin web app
Runs on the PC only.
- **Question bank:** filter by topic, difficulty, status and origin; create and edit questions.
- **Review queue:** keyboard-friendly approve, edit or reject, with Claude's notes in view.
- **Dashboard:** counts by topic and status.
- **Access:** an admin password. It is never bundled into the phone app.

---

## 12. UX and design

### 12.1 Navigation (Ionic tabs)
1. **Today:** the Daily Challenge card (not started, in progress, or done with the score). Streak joins it in M2.
2. **Practice** (M2): "My mix" or one topic, and the number of review items due.
3. **Profile:** topics, hidden questions, credits; stats, achievements and settings in M3–M4.

### 12.2 Screen inventory
- **Onboarding:** topic picker with a short "how the daily works"
- **Quiz:** question with timer · answer reveal · results
- **Tabs:** Today · Practice · Profile

### 12.3 Onboarding
Pick topics, read three lines on how it works, play. The first question is less than a minute from first launch.

### 12.4 Visual direction
Fun and colourful: rounded cards, bold type, one accent color per topic, light and dark modes following the system. Animations, sounds, haptics and an owl mascot, built ahead of the rest of M4 (ADR 0006, ADR 0007). The rules are in [docs/design.md](docs/design.md).

### 12.5 Accessibility
- WCAG 2.2 AA contrast, support for Android font scaling, and TalkBack labels on every control.
- Right and wrong are never shown by color alone; icons and text accompany them.
- Reduced-motion and extended-time options (M4).

### 12.6 Languages (M5)
- **FR-L1** The app is available in English and Serbian (Latin script). It starts in Serbian if the phone is set to Serbian, otherwise in English, and Profile has a language switch.
- **FR-L2** All app text follows the chosen language: screens, accessibility labels, Hoot's phrases, topic names, dates and notifications. Serbian plurals use all three forms (1 pitanje, 2 pitanja, 5 pitanja).
- **FR-L3** Questions, answers and explanations are translated by Claude in Claude Code, at no extra cost, and ship inside the app.
- **FR-L4** A question that doesn't survive translation (English spelling, wordplay, abbreviations) is left out of the Serbian set. A question not yet translated is asked in English, and only once no unseen translated question is left for that topic and difficulty (ADR 0009).
- **FR-L5** Switching language keeps all progress. Past results stay in the language they were played in.

---

## 13. Technical architecture

### 13.1 Stack
| Layer | Choice |
|---|---|
| Phone app | **Angular 22** (standalone components, signals, zoneless) + **Ionic 9** |
| Native shell | **Capacitor 9**: Android minSdk 26 (Android 8.0), compile/target SDK 37 (ADR 0001) |
| Storage on the phone | `@capacitor/preferences` |
| Content studio (PC) | ASP.NET Core on .NET 10 (admin API), Angular admin app, PostgreSQL 18 in Docker, a .NET content tool |
| Build and release | GitHub Actions and GitHub Releases, free for this public repository |

### 13.2 Architecture overview
```
PC: content studio (only needed to change questions)
  Open Trivia DB ─► content tool ─► PostgreSQL ◄─► admin API ◄─► admin web app
                        ▲  │
   Claude Code ─ drafts ┘  └─ export ─► questions.json (committed)
                                             │ git push
GitHub Actions ─► signed APK ─► GitHub Release
                                             │ download and install
Phone: Angular + Ionic app
  game engine  +  bundled questions.json  +  progress in on-device storage
  (no network)
```

### 13.3 Key technical decisions
- **All game logic runs on the phone**, in plain TypeScript with no UI dependencies, so it can be unit-tested.
- **Questions are bundled** in the APK as one JSON file, answers included. There is nothing to hide them from.
- **Progress is stored on the device** as versioned JSON. A new app version must read what older versions saved.
- **Tunables** (Appendix B) live in one file in the app, `game-config.ts`.
- **One signing key forever.** Android only installs an update over an app signed with the same key; a different key means uninstalling, which deletes progress.

### 13.4 Integrity and anti-cheat
Removed.

### 13.5 Data model
- **On the phone:** chosen topics · daily attempts by date (slots, answers, times, score, status) · when each question was last seen · hidden question ids · mistakes waiting for review and how many were learned · the latest practice round, rounds completed and practice XP · practice answers per day and topic (counted from this version on) · settings. Streaks, levels, mastery and achievements are worked out from this history rather than stored.
- **On the PC:** `topics` · `questions` · `question_options` · `content_batches`.

### 13.6 API surface
Used only by the admin app on the PC: `/api/admin/*`, `/api/topics`, `/health`.

### 13.7 Repository
```
/
├─ prd.md                 this document
├─ docs/adr/              architecture decision records
├─ api/                   .NET solution: admin API, domain, infrastructure, content tool, tests
├─ web/                   Angular workspace
│  ├─ projects/mobile     phone app (game engine in src/app/game, questions in public/content)
│  ├─ projects/admin      admin web app
│  ├─ projects/shared     generated admin API client
│  ├─ android/            Capacitor Android project
│  └─ capacitor.config.ts
└─ docker-compose.yml     PostgreSQL for the content studio
```

### 13.8 Quality and delivery
- **Game engine unit tests:** all 255 topic combinations give a valid E, E, M, M, H quiz; scores stay in bounds; resume and day rollover behave.
- **Web tests** with Vitest; **API tests** with xUnit and Testcontainers.
- **CI** on every push and pull request: build and test both, and build the APK. A push to `main` publishes a release (§15).

---

## 14. Non-functional requirements
| Area | Requirement |
|---|---|
| Offline | Everything works with no network. The app requests no data from anywhere |
| Performance | Cold start under 3 s on a mid-range phone |
| Durability | Progress survives app restarts and updates |
| Privacy | Nothing leaves the phone |
| Cost | Zero: nothing requires payment |
| Compatibility | Android 8.0+ (API 26); portrait phones |
| Accessibility | See §12.5 |
| Security | No secrets in the repository; the signing key is kept in GitHub secrets and backed up privately |

---

## 15. Distribution
- A push to `main` builds a release APK in GitHub Actions, signed with the owner's key from the repository's secrets, and attaches it to a GitHub Release.
- To install or update, open the release page on the phone, download the APK and open it. Android asks once to allow installs from the browser.
- Each build has a higher version number than the last, so it installs over the old one.
- Android's developer verification (enforced in some countries since September 2026, expected everywhere in 2027) leaves free routes: a limited-distribution account, or installing from the PC with `adb`.

---

## 16. Analytics
Removed: the app collects nothing.

---

## 17. Scope of work

### 17.1 Estimates
Focused developer-days with AI assistance.

| Milestone | Scope | Days |
|---|---|---|
| P1 On your phone | Question export and explanation import; game engine; on-device storage; screens; signed APK releases; removing the server's player features | 5–7 |
| M2 Habit loop | Streaks and freezes; XP and levels; practice and mistake review; reminders | 6–9 |
| M3 Progress | Stats and mastery; achievements; share card | 6–9 |
| M4 Polish | Theme, animations, sounds, haptics, owl mascot, icon and splash; extended time and reduced motion; progress backup | 4–7 |
| M5 Serbian | App text and language switch; translating the questions; checking | 3–5 |
| **Total remaining** | | **24–37** |

### 17.2 Milestones
| Milestone | Exit criteria | Status |
|---|---|---|
| M0 Foundations | The app shell talks to the API; migrations run; CI is green | Done |
| M1 Playable daily | Admin CRUD and import; ≥ 100 reviewed questions; daily and quiz UI | Done (under PRD 1.1) |
| **P1 On your phone** | §2.2 | **Current** |
| M2 Habit loop | Streaks, XP, practice with mistake review and reminders work offline Built |
| M3 Progress | Stats, mastery, achievements and share card | Built |
| M4 Polish | Accessibility options; a progress backup can be saved and restored; no known bugs after a week of daily use | Built; the week of daily use is still to come |
| M5 Serbian | Every screen and a full daily with explanations work in Serbian; switching language keeps progress | Built; 1,983 of 1,985 questions translated (ADR 0009) |

### 17.3 Cut-line
If it's more than wanted, stop after any milestone: each leaves a working app.

### 17.4 Content review effort
None required (§11.4).

---

## 18. Risks and mitigations
| # | Risk | Mitigation |
|---|---|---|
| R1 | Progress lost by uninstalling, clearing data or losing the phone | Updates install in place; a backup file in M4 |
| R2 | The signing key is lost, so updates can't install over the app | Keep a private copy of the keystore and its password outside the repository |
| R3 | Wrong or outdated questions | Claude's answer check excludes doubtful ones; "This question is wrong" removes the rest |
| R4 | Questions run out | More than a year's supply; import more; oldest-seen questions repeat |
| R5 | Android tightens sideloading | Free limited-distribution account or `adb` (§15) |

---

## 19. Assumptions
1. 5 questions a day, 20 s each, scored as in FR-D9.
2. The repository stays public, which makes Actions and Releases free and the question file public (CC BY-SA allows this with attribution).
3. The PC with Docker is available when the question set needs changing.
4. Explanations are filled in gradually; the app is usable without them.

---

## 20. Open questions
| # | Question | Decide by |
|---|---|---|
| O1 | App name and icon | Decided: **Kvizu**, with Hoot the owl as the icon (ADR 0009) |
| O2 | Whether image questions are worth adding | Decided: no (ADR 0009) |

---

## Appendix A — Decision log
| # | Topic | Decision |
|---|---|---|
| Q5–Q6 | Daily model | One timed Daily Challenge of 5 questions a day |
| Q10–Q13 | Topics and difficulty | 8 topics, at least 1 picked; easy→hard (E, E, M, M, H) |
| Q12 | Learning | Explanation after every answer |
| Q18–Q19 | Progression and scoring | Streak, XP, mastery, achievements; difficulty-weighted points plus a speed bonus |
| Q28 | Look and feel | Playful custom theme on Ionic, light and dark |
| P1 | Audience (10 Dec 2026) | Only the owner |
| P2 | Cost | Nothing may cost money |
| P3 | Distribution | An APK file, not Google Play |
| P4 | Dropped | Server, accounts, leaderboards, versus, ads, battle pass (ADR 0004) |
| P5 | Explanations | Drafted in Claude Code on the owner's subscription |
| P6 | Languages | English and Serbian (ADR 0008) |

## Appendix B — Tunable defaults (`game-config.ts`)
| Key | Default |
|---|---|
| `daily.slots` | E, E, M, M, H |
| `daily.timerSeconds` | 20 |
| `daily.extendedTimeFactor` | 1.5 |
| `scoring.basePoints` | E 50 / M 100 / H 150 |
| `scoring.speedBonusMax` | 0.5 |
| `practice.slots` | E, E, M, M, H |
| `practice.maxReviewItems` | 2 |
| `review.intervalsDays` | 1, 3, 7, 14 |
| `streak.freezeCap` | 2 |
| `streak.freezeEveryDays` | 7 |
| `xp.practicePerCorrect` | 5 |
| `xp.practicePerfectBonus` | 5 |
| `xp.levelStep` | 100 |
| `notifications.reminderDefault` | 19:00 |
| `notifications.atRiskTime` | 21:00 |
| `notifications.daysScheduled` | 14 |

## Appendix C — Glossary
| Term | Meaning |
|---|---|
| Daily Challenge | The once-a-day, timed 5-question quiz |
| Slot | One of the 5 positions in a quiz, each with a fixed difficulty |
| Practice round | An untimed 5-question round |
| Freeze | An item that automatically protects one missed streak day |
| Content studio | The PC setup that manages questions: database, admin app and content tool |

## Appendix D — References (checked December 2026)
- Capacitor 9 upgrade guide — https://capacitorjs.com/docs/updating/9-0
- Android developer verification — https://developer.android.com/developer-verification
- Open Trivia DB — https://opentdb.com

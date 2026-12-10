# Design guide

How Daily Trivia looks, moves and sounds. Follow it for every screen and component in the mobile app. Where it conflicts with accessibility (PRD §12.5), accessibility wins.

## 1. Feel

**Fun, colourful and rewarding, like a friendly game rather than a test.** Every answer gets a reaction, and good moments get a celebration. Being wrong is never punished or mocked: the app shows the right answer and teaches.

Reference screen: the quiz question and answer reveal. New screens should look like they belong next to it.

## 2. Where values live

- Colours, fonts and radii are CSS variables in `web/projects/mobile/src/theme/variables.scss`. Never hard-code a hex colour, font or size in a component; add a variable there and use it.
- Animation durations and easings are variables too (`--dt-motion-*`, added with the first animation).
- If a value you need is missing, add it to the theme and to this guide in the same change.

## 3. Colour

| Role | Variable | Use |
|---|---|---|
| Primary (purple) | `--ion-color-primary` | Main buttons, active tab, progress |
| Secondary (orange) | `--ion-color-secondary` | Highlights, streak, "new" badges. Text on it is dark, not white |
| Topic accents | `--dt-topic-*` | Each topic's card, chip and question header. One topic colour per screen area |
| Correct | `--ion-color-success` | Correct answer, always with a checkmark icon and the word "Correct" |
| Wrong | `--ion-color-danger` | Wrong answer, always with a cross icon and the word "Wrong" |

- Bright, saturated colours on a warm, speckled cream background (deep plum in dark mode). No pure white surfaces. Use large areas of colour (cards, headers), not thin coloured lines.
- **No colour-fade gradients.** Big cards are flat illustrations: Hoot's night sky (`ui/night-sky.ts`) with a moon, stars and hills.
- Right and wrong are never shown by colour alone (PRD §12.5).
- Text meets WCAG AA contrast (4.5:1, or 3:1 for large bold text) in light and dark mode. Check new colour pairs before using them.
- Light and dark mode follow the phone's setting. Every colour must work in both.

## 4. Shape and type

- **Font:** Nunito, bold and rounded. Bundle it with the app (SIL Open Font License, free). Never load fonts from the internet: the app is offline.
- **Weights:** 800 for titles and big numbers, 700 for buttons and answer options, 400–600 for body text.
- **Sizes:** question text 20px, answer options 18px, body 16px, captions 14px minimum. Use `rem` so Android font scaling works; never fix the height of a box that holds text.
- **Corners:** cards 20px, buttons and answer options 16px, chips fully round.
- **Spacing:** multiples of 4px. Screens have 16px side padding; cards have 16–20px inside.
- **Depth:** soft, low shadows (or a 3–4px darker "bottom edge" on buttons for a chunky, pressable look). No harsh black shadows.
- **Tap targets:** at least 48 × 48px. Answer options fill the width.

## 5. Icons

- One set only: **Ionicons**, already in the app (free, bundled). Register them with `addIcons`.
- Outline icons for navigation and neutral actions (tabs, settings). Filled icons for status and feedback (correct, wrong, streak, trophy).
- Every icon-only button has an accessible label. Decorative icons are hidden from TalkBack.
- No emoji as UI icons; they look different on every phone.

## 6. Motion

Animations make the app feel alive. They must never slow the player down.

- **Animate `transform` and `opacity` only**, so it stays smooth on mid-range Android phones.
- **Durations:** taps and pops 150–250ms; screen transitions 250–350ms; celebrations up to 1.2s. Nothing blocks input for more than 300ms.
- **Easing:** a springy overshoot for pops (`cubic-bezier(0.34, 1.56, 0.64, 1)`), ease-out for things entering, ease-in for things leaving.
- **The timer never waits for an animation.** Animations run after the answer is locked in, or alongside play.

| Moment | Animation |
|---|---|
| Tap a button or option | Quick squash (scale 0.95) and spring back |
| Correct answer | Option pops (scale up to 1.05 and back), checkmark bounces in |
| Wrong answer | Short horizontal shake, then the correct option pops |
| Points and score | Numbers count up |
| Daily done | Results card slides up; stars or points pop in one by one |
| Perfect score, new streak record | Confetti burst. Keep it rare so it stays special |
| Timer under 5s | Timer pulses gently and turns orange |

**Reduced motion:** when the phone or the app's setting asks for reduced motion (PRD §12.5), replace movement with simple fades and skip confetti and shakes.

## 7. Sound and haptics

- Short, bright, cartoony sounds (under 1 second): tap, correct, wrong (soft and friendly, never a harsh buzzer), timer tick for the last 5 seconds, celebration.
- Quiet by default and never overlapping. Not every tap needs a sound; tap sounds only on answer options and topic picks.
- One **Sounds and vibration** switch in Profile settings, saved on the phone. When it is off the app stays silent, even during celebrations.
- Sounds must be free. The app synthesizes them itself (`core/feedback.service.ts`), so there are no files or licences to track. A recorded sound added later must be CC0 or made for the app, bundled and credited.
- Haptics with `@capacitor/haptics`: a light tap on answer select, success on correct, a soft warning on wrong. They follow the same switch as sounds.

## 8. Mascot: the owl

A friendly cartoon owl that reacts to the player. Working name: **Hoot** (the owner may rename it).

- **Look:** round and chunky, big eyes, drawn in the app's purple and orange with flat colours and a thick soft outline. Simple enough to read at 48px.
- **Format:** SVG, made for this app (drawn by the owner or by Claude), so it costs nothing and scales cleanly. It is one component, `ui/owl.ts`, with a `pose` input.
- **Poses:** idle, thinking, happy (correct), cheering (perfect score, streak), kind "oops" (wrong, never sad or angry at the player), sleepy (today's challenge done, come back tomorrow), waving (onboarding).
- **Where it appears:** onboarding, results, empty states and the "come back tomorrow" card. It may react briefly after an answer. It never covers the question, answers or timer, and it doesn't appear on every screen.
- **Voice:** short, warm, a little silly. "Nice one!" "Owl-most had it!" Never sarcastic, never shaming.
- **Animation:** small idle motion (a blink every few seconds, a slight bob). Reactions use the motion rules above.
- The mascot is decorative: hide it from TalkBack unless it says something, then the text is readable.

## 9. Do and don't

| Do | Don't |
|---|---|
| Use theme variables | Hard-code colours, sizes or fonts in components |
| Give every answer a reaction | Leave the player unsure whether they were right |
| Celebrate rare wins big, and common ones small | Put confetti on every correct answer |
| Show the right answer kindly after a mistake | Use red screens, harsh buzzers or mocking text |
| Keep the question screen focused on the question | Add decoration that competes with the question or timer |
| Use one icon set (Ionicons) | Mix icon styles or use emoji as icons |
| Bundle fonts, sounds and art in the app | Load anything from the internet |
| Use free assets and credit them | Use assets without a clear free licence |

## 10. What is built

The theme, bundled Nunito font, owl, animations, sounds and haptics are in the app (ADR 0007). Shared motion lives in `styles.scss`, colors and shapes in `theme/variables.scss`, and shared pieces (owl, topic icon, confetti, counting score) in `app/ui/`.

Still to come in M4: app icon and splash screen, and an in-app reduced-motion setting (the phone's own setting is already followed).

## 11. Checklist for UI changes

- [ ] Uses theme variables, no hard-coded colours or sizes
- [ ] Works in light and dark mode, with AA contrast
- [ ] Right and wrong shown with an icon and text, not just colour
- [ ] Every control has an accessible label; tap targets are 48px or more
- [ ] Text still fits with large Android font sizes
- [ ] Animations use transform and opacity, stay within the durations, and have a reduced-motion version
- [ ] Sounds and haptics respect their settings
- [ ] Any new asset is free, bundled and credited

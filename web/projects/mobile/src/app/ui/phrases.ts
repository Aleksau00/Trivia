/** What Hoot says: short and warm, never sarcastic or shaming (docs/design.md §8). */
const RIGHT = ['Nice one!', 'Owl-some!', 'You nailed it!', 'Big brain move!', 'Hoot hoot!'];
const WRONG = [
  'Owl-most had it!',
  'Now you know!',
  'The next one’s yours!',
  'Tricky one!',
  'Keep going!',
];

/** The same question always gets the same phrase, so it doesn't change while on screen. */
export function reaction(correct: boolean, index: number): string {
  const phrases = correct ? RIGHT : WRONG;
  return phrases[index % phrases.length];
}

import { serbianPool } from './localize';
import { testBank } from './testing';

describe('serbianPool', () => {
  const { questions } = testBank(2);
  const first = questions[0];
  const sibling = questions[1];
  const translations = {
    [first.id]: { prompt: 'Pitanje', options: ['Da', 'A', 'B', 'V'], explanation: 'Zato.' },
  };

  it('uses the Serbian text, keeping the right answer in place', () => {
    const picked = serbianPool(questions, translations, {}).find((q) => q.id === first.id);

    expect(picked).toMatchObject({ prompt: 'Pitanje', correct: first.correct });
  });

  it('leaves English questions out while an unseen Serbian one is left (FR-L4)', () => {
    const ids = serbianPool(questions, translations, {}).map((q) => q.id);

    expect(ids).not.toContain(sibling.id);
  });

  it('falls back to English once the Serbian ones are used up', () => {
    const ids = serbianPool(questions, translations, { [first.id]: '2026-01-01' }).map((q) => q.id);

    expect(ids).toContain(sibling.id);
  });
});

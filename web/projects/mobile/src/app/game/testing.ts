import type { Difficulty, Question, QuestionBank } from './model';
import type { ProgressStore } from './progress-store';

/** A small question bank for tests: `perCell` questions for every topic and difficulty. */
export function testBank(perCell = 4): QuestionBank {
  const difficulties: Difficulty[] = ['easy', 'medium', 'hard'];
  const topics = [1, 2, 3, 4, 5, 6, 7, 8].map((id) => ({
    id,
    slug: `topic-${id}`,
    name: `Topic ${id}`,
    accentColor: '#000000',
  }));
  const questions: Question[] = [];
  for (const topic of topics) {
    for (const difficulty of difficulties) {
      for (let i = 0; i < perCell; i++) {
        const id = questions.length + 1;
        questions.push({
          id,
          topicId: topic.id,
          difficulty,
          type: 'multipleChoice',
          prompt: `Question ${id}`,
          options: [`Right ${id}`, 'Wrong A', 'Wrong B', 'Wrong C'],
          correct: 0,
          explanation: `Because ${id}.`,
        });
      }
    }
  }
  return { version: 1, attribution: 'Test questions', topics, questions };
}

/** Progress kept in memory, so a test can "restart the app" with the same data. */
export class MemoryStore implements ProgressStore {
  saved: string | null = null;
  aside: string | null = null;

  async load(): Promise<string | null> {
    return this.saved;
  }

  async save(value: string): Promise<void> {
    this.saved = value;
  }

  async setAside(value: string): Promise<void> {
    this.aside = value;
  }
}

/** A repeatable stand-in for Math.random (mulberry32). */
export function seededRandom(seed: number): () => number {
  let state = seed;
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let t = Math.imul(state ^ (state >>> 15), 1 | state);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

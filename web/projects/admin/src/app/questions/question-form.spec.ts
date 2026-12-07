import { AdminQuestionDto } from '@daily-trivia/shared';
import { questionForm, resetOptions, toRequest } from './question-form';

const question: AdminQuestionDto = {
  id: 7,
  topicId: 3,
  type: 'multipleChoice',
  difficulty: 'hard',
  prompt: 'Which river flows through Belgrade?',
  explanation: 'The Sava meets the Danube in Belgrade.',
  sourceUrl: null,
  origin: 'manual',
  attribution: null,
  status: 'draft',
  options: [
    { id: 1, text: 'Rhine', isCorrect: false },
    { id: 2, text: 'Danube', isCorrect: true },
    { id: 3, text: 'Volga', isCorrect: false },
    { id: 4, text: 'Elbe', isCorrect: false },
  ],
  scheduledFor: null,
  timesServed: 0,
  createdAt: '2026-12-01T00:00:00Z',
  updatedAt: '2026-12-01T00:00:00Z',
  aiReview: null,
};

describe('question form', () => {
  it('round-trips a question into a save request', () => {
    const request = toRequest(questionForm(question));

    expect(request).toEqual({
      topicId: 3,
      type: 'multipleChoice',
      difficulty: 'hard',
      prompt: 'Which river flows through Belgrade?',
      explanation: 'The Sava meets the Danube in Belgrade.',
      sourceUrl: null,
      options: [
        { text: 'Rhine', isCorrect: false },
        { text: 'Danube', isCorrect: true },
        { text: 'Volga', isCorrect: false },
        { text: 'Elbe', isCorrect: false },
      ],
    });
  });

  it('starts a new question as four blank options', () => {
    const form = questionForm();

    expect(form.controls.options.length).toBe(4);
    expect(form.valid).toBe(false);
  });

  it('switching to true/false gives True and False', () => {
    const form = questionForm(question);

    resetOptions(form, 'trueFalse');

    expect(toRequest(form).options).toEqual([
      { text: 'True', isCorrect: true },
      { text: 'False', isCorrect: false },
    ]);
  });

  it('sends a blank source URL as null', () => {
    const form = questionForm(question);
    form.controls.sourceUrl.setValue('   ');

    expect(toRequest(form).sourceUrl).toBeNull();
  });
});

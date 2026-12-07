import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import {
  AnswerResultDto,
  Api,
  DailyQuestionDto,
  getDailyQuestion,
  getTopics,
  submitDailyAnswer,
} from '@daily-trivia/shared';
import { PlayPage } from './play.page';

const question: DailyQuestionDto = {
  slotIndex: 0,
  questionCount: 5,
  topicId: 1,
  difficulty: 'easy',
  type: 'multipleChoice',
  prompt: 'Which gas do plants take in for photosynthesis?',
  options: ['Oxygen', 'Carbon dioxide', 'Nitrogen', 'Helium'],
  timeLimitMs: 20_000,
  remainingMs: 20_000,
};

const wrongAnswer: AnswerResultDto = {
  slotIndex: 0,
  isCorrect: false,
  timedOut: false,
  chosenOptionIndex: 0,
  correctOptionIndex: 1,
  points: 0,
  explanation: 'Plants turn carbon dioxide and water into sugars.',
  sourceUrl: null,
  score: 0,
  attemptFinished: false,
};

describe('PlayPage', () => {
  const invoke = vi.fn(async (fn: unknown) => {
    if (fn === getDailyQuestion) return question;
    if (fn === submitDailyAnswer) return wrongAnswer;
    if (fn === getTopics) return [{ id: 1, slug: 'science', name: 'Science', accentColor: '#2F80ED' }];
    throw new Error('unexpected call');
  });

  beforeEach(async () => {
    invoke.mockClear();
    await TestBed.configureTestingModule({
      imports: [PlayPage],
      providers: [provideIonicAngular(), provideRouter([]), { provide: Api, useValue: { invoke } }],
    }).compileComponents();
  });

  const settle = async (fixture: { whenStable(): Promise<unknown>; detectChanges(): void }) => {
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  it('shows the question with its options and topic', async () => {
    const fixture = TestBed.createComponent(PlayPage);
    await settle(fixture);
    const host = fixture.nativeElement as HTMLElement;

    expect(host.querySelector('h1')?.textContent).toContain('photosynthesis');
    expect(host.querySelectorAll('button.option')).toHaveLength(4);
    expect(host.textContent).toContain('Science');
    expect(host.querySelector('[role="timer"]')?.textContent).toContain('20 s');
  });

  it('reveals the right answer with text labels, not color alone', async () => {
    const fixture = TestBed.createComponent(PlayPage);
    await settle(fixture);
    const host = fixture.nativeElement as HTMLElement;

    (host.querySelectorAll('button.option')[0] as HTMLButtonElement).click();
    await settle(fixture);

    const options = host.querySelectorAll('button.option');
    expect(options[0].textContent).toContain('Your answer');
    expect(options[1].textContent).toContain('Correct answer');
    expect(host.querySelector('[data-testid="verdict"]')?.textContent).toContain('Not quite');
    expect(host.textContent).toContain('carbon dioxide and water');
    expect(invoke).toHaveBeenCalledWith(submitDailyAnswer, { body: { slotIndex: 0, optionIndex: 0 } });
    expect([...options].every((o) => (o as HTMLButtonElement).disabled)).toBe(true);
  });
});

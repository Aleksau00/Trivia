import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import {
  adminChangeQuestionStatus,
  adminGetQuestion,
  adminListQuestions,
  AdminQuestionDto,
  AiReviewDto,
  adminUpdateQuestion,
  Api,
  getTopics,
} from '@daily-trivia/shared';
import { byTopicInTurn, ReviewPage } from './review.page';

let aiReview: AiReviewDto | null = null;

function question(id: number, explanation = ''): AdminQuestionDto {
  return {
    id,
    topicId: 1,
    type: 'trueFalse',
    difficulty: 'easy',
    prompt: `Question ${id}?`,
    explanation,
    sourceUrl: null,
    origin: 'openTdb',
    attribution: 'Open Trivia DB (opentdb.com), CC BY-SA 4.0',
    status: 'draft',
    options: [
      { id: id * 10, text: 'True', isCorrect: true },
      { id: id * 10 + 1, text: 'False', isCorrect: false },
    ],
    scheduledFor: null,
    timesServed: 0,
    createdAt: '2026-12-01T00:00:00Z',
    updatedAt: '2026-12-01T00:00:00Z',
    aiReview,
  };
}

describe('byTopicInTurn', () => {
  it('takes topics in turn, keeping the order within each', () => {
    const items = [
      { id: 1, topicId: 5 },
      { id: 2, topicId: 5 },
      { id: 3, topicId: 5 },
      { id: 4, topicId: 1 },
      { id: 5, topicId: null },
      { id: 6, topicId: 1 },
    ];
    expect(byTopicInTurn(items).map((i) => i.id)).toEqual([1, 4, 5, 2, 6, 3]);
  });
});

describe('ReviewPage', () => {
  let pending: number[];
  let drafts: number[];
  const invoke = vi.fn(async (fn: unknown, params?: { id?: number; body?: unknown; status?: string[] }) => {
    if (fn === getTopics) return [{ id: 1, slug: 'science', name: 'Science', accentColor: '#2F80ED' }];
    if (fn === adminListQuestions) {
      const ids = params!.status!.includes('draft') ? drafts : pending;
      return { items: ids.map((id) => ({ id, topicId: 1 })), total: ids.length, page: 1, pageSize: 50 };
    }
    if (fn === adminGetQuestion) return question(params!.id!);
    if (fn === adminUpdateQuestion) return question(params!.id!);
    if (fn === adminChangeQuestionStatus) {
      pending = pending.filter((id) => id !== params!.id);
      return question(params!.id!);
    }
    throw new Error('unexpected call');
  });

  beforeEach(async () => {
    pending = [1, 2];
    drafts = [];
    aiReview = null;
    invoke.mockClear();
    await TestBed.configureTestingModule({
      imports: [ReviewPage],
      providers: [provideRouter([]), { provide: Api, useValue: { invoke } }],
    }).compileComponents();
  });

  const settle = async (fixture: { whenStable(): Promise<unknown>; detectChanges(): void }) => {
    for (let i = 0; i < 3; i++) {
      await new Promise((resolve) => setTimeout(resolve));
      fixture.detectChanges();
      await fixture.whenStable();
    }
  };

  const key = (k: string) => document.dispatchEvent(new KeyboardEvent('keydown', { key: k, bubbles: true }));

  it('asks for questions Claude has checked, oldest first, and not for drafts', async () => {
    const fixture = TestBed.createComponent(ReviewPage);
    await settle(fixture);
    expect(invoke).toHaveBeenCalledWith(adminListQuestions, expect.objectContaining({ status: ['inReview'], sort: 'oldest' }));
    expect(invoke).not.toHaveBeenCalledWith(adminListQuestions, expect.objectContaining({ status: ['draft'] }));
    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelector('h2')?.textContent).toContain('Question 1?');
    // The correct option is marked in text, not by color alone.
    expect(host.querySelector('li.correct')?.textContent).toContain('Correct');
  });

  it('shows drafts only when asked, after the checked questions', async () => {
    pending = [];
    drafts = [7];
    const fixture = TestBed.createComponent(ReviewPage);
    await settle(fixture);
    const host = fixture.nativeElement as HTMLElement;
    expect(host.textContent).toContain('Nothing left to review that Claude has checked');

    host.querySelector<HTMLInputElement>('input[type=checkbox]')!.click();
    await settle(fixture);

    expect(invoke).toHaveBeenCalledWith(adminListQuestions, expect.objectContaining({ status: ['draft'] }));
    expect(host.querySelector('h2')?.textContent).toContain('Question 7?');
  });

  it('saves a new explanation, approves, and moves on with the A key', async () => {
    const fixture = TestBed.createComponent(ReviewPage);
    await settle(fixture);
    const textarea = (fixture.nativeElement as HTMLElement).querySelector('textarea')!;
    textarea.value = 'True: it is.';
    textarea.dispatchEvent(new Event('input'));
    await settle(fixture);

    key('a');
    await settle(fixture);

    expect(invoke).toHaveBeenCalledWith(
      adminUpdateQuestion,
      expect.objectContaining({ id: 1, body: expect.objectContaining({ explanation: 'True: it is.' }) }),
    );
    expect(invoke).toHaveBeenCalledWith(adminChangeQuestionStatus, { id: 1, body: { status: 'approved' } });
    expect((fixture.nativeElement as HTMLElement).querySelector('h2')?.textContent).toContain('Question 2?');
  });

  it('rejects by archiving, and skips without changing anything', async () => {
    const fixture = TestBed.createComponent(ReviewPage);
    await settle(fixture);

    key('s');
    await settle(fixture);
    expect((fixture.nativeElement as HTMLElement).querySelector('h2')?.textContent).toContain('Question 2?');
    expect(invoke).not.toHaveBeenCalledWith(adminChangeQuestionStatus, expect.anything());

    key('r');
    await settle(fixture);
    expect(invoke).toHaveBeenCalledWith(adminChangeQuestionStatus, { id: 2, body: { status: 'archived' } });
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Nothing left to review');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Show the 1 skipped again');
  });

  it('ignores shortcut keys while typing', async () => {
    const fixture = TestBed.createComponent(ReviewPage);
    await settle(fixture);
    const textarea = (fixture.nativeElement as HTMLElement).querySelector('textarea')!;

    textarea.dispatchEvent(new KeyboardEvent('keydown', { key: 'a', bubbles: true }));
    await settle(fixture);

    expect(invoke).not.toHaveBeenCalledWith(adminChangeQuestionStatus, expect.anything());
  });

  it('shows Claude\x27s doubts and drafted explanation in words', async () => {
    aiReview = {
      model: 'claude-opus-5-5',
      reviewedAt: '2026-12-07T12:00:00Z',
      explanationDrafted: true,
      verdict: 'disagrees',
      verdictReason: 'Another option is also true.',
      estimatedDifficulty: 'hard',
      suggestedTopicId: null,
      topicAssigned: true,
      issues: ['timeSensitive'],
      weakDistractors: [],
    };
    const fixture = TestBed.createComponent(ReviewPage);
    await settle(fixture);
    const text = (fixture.nativeElement as HTMLElement).querySelector('adm-ai-review')?.textContent ?? '';

    expect(text).toContain('Claude doubts the marked answer');
    expect(text).toContain('Another option is also true.');
    expect(text).toContain('Claude drafted the explanation');
    expect(text).toContain('Difficulty estimate: Hard (set as Easy)');
    expect(text).toContain('Time-sensitive');
    expect(text).toContain('Claude placed this question in Science');
  });
});

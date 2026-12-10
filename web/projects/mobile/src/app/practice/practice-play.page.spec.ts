import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { GameService } from '../game/game.service';
import { PROGRESS_STORE } from '../game/progress-store';
import { QUESTION_BANK } from '../game/question-bank';
import { MemoryStore, testBank } from '../game/testing';
import { PracticePlayPage } from './practice-play.page';

describe('PracticePlayPage', () => {
  const bank = testBank();

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PracticePlayPage],
      providers: [
        provideIonicAngular(),
        provideRouter([]),
        { provide: QUESTION_BANK, useValue: async () => bank },
        { provide: PROGRESS_STORE, useValue: new MemoryStore() },
      ],
    }).compileComponents();
    const game = TestBed.inject(GameService);
    await game.saveInterests([1]);
    await game.startPractice(null);
  });

  async function open() {
    const fixture = TestBed.createComponent(PracticePlayPage);
    const settle = async () => {
      await new Promise((resolve) => setTimeout(resolve));
      fixture.detectChanges();
      await fixture.whenStable();
    };
    await settle();
    const host = fixture.nativeElement as HTMLElement;
    const options = () => [...host.querySelectorAll<HTMLButtonElement>('button.option')];
    const click = async (element: HTMLElement) => {
      element.click();
      await settle();
    };
    const answer = (right: boolean) => click(options().find((o) => !!o.textContent?.includes('Right') === right)!);
    return { host, options, click, answer };
  }

  it('shows a question with no timer (FR-P1)', async () => {
    const { host, options } = await open();

    expect(host.textContent).toContain('Question 1 of 5');
    expect(options()).toHaveLength(4);
    expect(host.querySelector('[role="timer"]')).toBeNull();
  });

  it('reveals the answer and explanation, and lets the player mark it wrong (FR-P5)', async () => {
    const { host, click, answer } = await open();

    await answer(false);

    expect(host.querySelector('[data-testid="verdict"]')?.textContent).toContain('Not quite');
    expect(host.textContent).toContain('Correct answer');
    expect(host.textContent).toContain('Because');
    await click(host.querySelector<HTMLElement>('ion-button.flag')!);
    expect(TestBed.inject(GameService).hidden()).toHaveLength(1);
  });

  it('shows the score and XP after five questions, then plays another round', async () => {
    const { host, click, answer } = await open();

    for (let i = 0; i < 5; i++) {
      await answer(true);
      await click(host.querySelector<HTMLElement>('ion-button.next')!);
    }

    expect(host.querySelector('[data-testid="round-score"]')?.textContent).toContain('5 / 5');
    expect(host.textContent).toContain('+30 XP');
    await click(host.querySelector<HTMLElement>('ion-button.another')!);
    expect(host.textContent).toContain('Question 1 of 5');
  });
});

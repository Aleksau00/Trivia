import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { GameService } from '../game/game.service';
import { PROGRESS_STORE } from '../game/progress-store';
import { QUESTION_BANK } from '../game/question-bank';
import { MemoryStore, testBank } from '../game/testing';
import { PlayPage } from './play.page';

describe('PlayPage', () => {
  const bank = testBank();

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PlayPage],
      providers: [
        provideIonicAngular(),
        provideRouter([]),
        { provide: QUESTION_BANK, useValue: async () => bank },
        { provide: PROGRESS_STORE, useValue: new MemoryStore() },
      ],
    }).compileComponents();
    const game = TestBed.inject(GameService);
    await game.saveInterests([1]);
    await game.start();
  });

  const settle = async (fixture: { whenStable(): Promise<unknown>; detectChanges(): void }) => {
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  async function open() {
    const fixture = TestBed.createComponent(PlayPage);
    await settle(fixture);
    const host = fixture.nativeElement as HTMLElement;
    const options = () => [...host.querySelectorAll<HTMLButtonElement>('button.option')];
    const answerWrong = async () => {
      options().find((o) => !o.textContent?.includes('Right'))!.click();
      await settle(fixture);
    };
    return { fixture, host, options, answerWrong };
  }

  it('shows the question with its options and topic', async () => {
    const { host, options } = await open();

    expect(host.querySelector('h1')?.textContent).toContain('Question');
    expect(options()).toHaveLength(4);
    expect(host.textContent).toContain('Topic 1');
    expect(host.querySelector('[role="timer"]')?.textContent).toContain('20 s');
  });

  it('reveals the right answer with text labels, not color alone', async () => {
    const { host, options, answerWrong } = await open();

    await answerWrong();

    expect(host.querySelector('[data-testid="verdict"]')?.textContent).toContain('Not quite');
    expect(options().find((o) => o.textContent?.includes('Right'))?.textContent).toContain('Correct answer');
    expect(host.textContent).toContain('Your answer');
    expect(host.textContent).toContain('Because');
  });

  it('lets the player mark a question as wrong (FR-R1)', async () => {
    const { fixture, host, answerWrong } = await open();
    await answerWrong();

    const flag = host.querySelector<HTMLElement>('ion-button.flag')!;
    expect(flag.textContent).toContain('This question is wrong');
    flag.click();
    await settle(fixture);

    expect(TestBed.inject(GameService).hidden()).toHaveLength(1);
    expect(flag.textContent).toContain('You won’t get this one again');
  });
});

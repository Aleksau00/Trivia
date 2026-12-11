import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { GameService } from '../game/game.service';
import { PROGRESS_STORE } from '../game/progress-store';
import { QUESTION_BANK } from '../game/question-bank';
import { MemoryStore, testBank } from '../game/testing';
import { StatsPage } from './stats.page';

describe('StatsPage', () => {
  it('shows the streak, topics and achievements after a finished daily', async () => {
    await TestBed.configureTestingModule({
      imports: [StatsPage],
      providers: [
        provideIonicAngular(),
        provideRouter([]),
        { provide: QUESTION_BANK, useValue: async () => testBank() },
        { provide: PROGRESS_STORE, useValue: new MemoryStore() },
      ],
    }).compileComponents();
    const game = TestBed.inject(GameService);
    await game.saveInterests([1]);
    await game.start();
    for (let i = 0; i < 5; i++) {
      const next = await game.nextQuestion();
      if (next.kind === 'question') {
        const right = next.question.options.findIndex((o) => o.startsWith('Right'));
        await game.answer(next.question.date, next.question.slotIndex, right);
      }
    }

    const fixture = TestBed.createComponent(StatsPage);
    fixture.componentInstance.ionViewWillEnter();
    await new Promise((resolve) => setTimeout(resolve));
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelector('[data-testid="streak"]')?.textContent).toContain('1');
    expect(host.textContent).toContain('Topic 1');
    expect(host.textContent).toContain('First Steps');
    expect(host.textContent).toContain('Level');
  });
});

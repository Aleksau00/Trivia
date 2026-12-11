import { Component, DestroyRef, effect, inject, input, signal } from '@angular/core';

const DURATION_MS = 800;

/** A number that counts up from zero. With reduced motion it just appears. */
@Component({
  selector: 'dt-count-up',
  template: `{{ shown() }}`,
})
export class CountUp {
  readonly value = input.required<number>();
  protected readonly shown = signal(0);
  private frame = 0;

  constructor() {
    effect(() => this.run(this.value()));
    inject(DestroyRef).onDestroy(() => this.stop());
  }

  private run(target: number): void {
    this.stop();
    if (
      globalThis.matchMedia?.('(prefers-reduced-motion: no-preference)').matches !== true ||
      document.documentElement.classList.contains('dt-reduce-motion')
    ) {
      this.shown.set(target);
      return;
    }
    const start = performance.now();
    const step = (now: number) => {
      const share = Math.min(1, Math.max(0, (now - start) / DURATION_MS));
      this.shown.set(Math.round(target * (1 - (1 - share) ** 3)));
      if (share < 1) {
        this.frame = requestAnimationFrame(step);
      }
    };
    this.frame = requestAnimationFrame(step);
  }

  private stop(): void {
    if (this.frame) {
      cancelAnimationFrame(this.frame);
      this.frame = 0;
    }
  }
}

import { Component } from '@angular/core';

const COLORS = ['primary', 'secondary', 'success', 'danger'];
const TOPIC_COLORS = ['sports', 'geography', 'arts-literature', 'science'];
const PALETTE = [
  ...COLORS.map((c) => `--ion-color-${c}`),
  ...TOPIC_COLORS.map((t) => `--dt-topic-${t}`),
];

/** A burst of confetti for rare wins, such as a perfect score (docs/design.md §6). */
@Component({
  selector: 'dt-confetti',
  host: { 'aria-hidden': 'true' },
  template: `
    @for (piece of pieces; track $index) {
      <i
        [style.left.%]="piece.left"
        [style.background]="piece.color"
        [style.animation-delay.ms]="piece.delay"
        [style.--drift.px]="piece.drift"
      ></i>
    }
  `,
  styles: `
    :host {
      position: fixed;
      inset: 0;
      overflow: hidden;
      pointer-events: none;
      z-index: 1000;
    }
    i {
      position: absolute;
      top: 0;
      width: 9px;
      height: 14px;
      border-radius: 2px;
      opacity: 0;
      animation: fall var(--dt-motion-celebrate) ease-in forwards;
    }
    @keyframes fall {
      from {
        transform: translate(0, -20px) rotate(0);
        opacity: 1;
      }
      to {
        transform: translate(var(--drift), 80vh) rotate(540deg);
        opacity: 0;
      }
    }
    @media (prefers-reduced-motion: reduce) {
      :host {
        display: none;
      }
    }
  `,
})
export class Confetti {
  protected readonly pieces = Array.from({ length: 48 }, (_, i) => ({
    left: Math.random() * 100,
    delay: Math.random() * 300,
    drift: Math.random() * 120 - 60,
    color: `var(${PALETTE[i % PALETTE.length]})`,
  }));
}

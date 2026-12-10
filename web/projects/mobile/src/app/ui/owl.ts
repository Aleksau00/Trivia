import { Component, input } from '@angular/core';

export type OwlPose = 'idle' | 'thinking' | 'happy' | 'cheering' | 'oops' | 'sleepy' | 'waving';

/**
 * Hoot, the mascot (docs/design.md §8). The drawing is decorative and hidden from TalkBack; what the owl
 * says is ordinary text.
 */
@Component({
  selector: 'dt-owl',
  host: { '[attr.data-pose]': 'pose()', '[class.small]': 'small()' },
  template: `
    <svg viewBox="0 0 120 120" aria-hidden="true" focusable="false">
      <g class="bob">
        <!-- feet -->
        <path class="beak" d="M42 106l-6 9h8l3-5 3 5h8l-6-9zM70 106l-6 9h8l3-5 3 5h8l-6-9z" />
        <!-- body with ear tufts -->
        <path
          class="body"
          d="M26 34L22 8l24 13q14-5 28 0L98 8l-4 26q10 14 10 36c0 26-20 40-44 40S16 96 16 70q0-22 10-36z"
        />
        <ellipse class="belly" cx="60" cy="87" rx="25" ry="20" />

        <!-- wings -->
        @if (pose() === 'cheering') {
          <path class="wing flap-left" d="M22 66C6 60 2 40 8 30c14 4 22 16 22 28z" />
          <path class="wing flap-right" d="M98 66c16-6 20-26 14-36-14 4-22 16-22 28z" />
        } @else if (pose() === 'waving') {
          <path class="wing" d="M20 60c-8 14-6 30 6 38 6-12 6-26-6-38z" />
          <path class="wing wave" d="M98 66c16-6 20-26 14-36-14 4-22 16-22 28z" />
        } @else {
          <path class="wing" d="M20 60c-8 14-6 30 6 38 6-12 6-26-6-38z" />
          <path class="wing" d="M100 60c8 14 6 30-6 38-6-12-6-26 6-38z" />
        }

        <!-- eyes -->
        <circle class="eye" cx="42" cy="50" r="18" />
        <circle class="eye" cx="78" cy="50" r="18" />
        @switch (pose()) {
          @case ('happy') {
            <path class="line" d="M32 54q10-14 20 0M68 54q10-14 20 0" />
          }
          @case ('cheering') {
            <path class="line" d="M32 54q10-14 20 0M68 54q10-14 20 0" />
          }
          @case ('sleepy') {
            <path class="line" d="M32 50q10 10 20 0M68 50q10 10 20 0" />
            <path class="line zzz" d="M100 6h10l-10 11h10" />
          }
          @case ('thinking') {
            <circle class="pupil" cx="47" cy="45" r="7" />
            <circle class="pupil" cx="83" cy="45" r="7" />
          }
          @case ('oops') {
            <g class="blink">
              <circle class="pupil" cx="44" cy="53" r="9" />
              <circle class="pupil" cx="76" cy="53" r="9" />
              <circle class="eye" cx="47" cy="50" r="3" />
              <circle class="eye" cx="79" cy="50" r="3" />
            </g>
            <path class="line" d="M30 31l16-6M90 31l-16-6" />
          }
          @default {
            <g class="blink">
              <circle class="pupil" cx="45" cy="51" r="8" />
              <circle class="pupil" cx="75" cy="51" r="8" />
              <circle class="eye" cx="48" cy="48" r="2.5" />
              <circle class="eye" cx="78" cy="48" r="2.5" />
            </g>
          }
        }

        <path class="beak" d="M52 63h16l-8 13z" />
      </g>
    </svg>
    @if (says()) {
      <p class="bubble">{{ says() }}</p>
    }
  `,
  styles: `
    :host {
      display: flex;
      align-items: center;
      gap: 12px;
    }
    svg {
      flex: none;
      width: 96px;
      height: 96px;
      overflow: visible;
    }
    :host(.small) svg {
      width: 64px;
      height: 64px;
    }
    .body,
    .wing,
    .beak,
    .eye,
    .line {
      stroke: var(--dt-owl-outline);
      stroke-width: 3.5;
      stroke-linejoin: round;
      stroke-linecap: round;
    }
    .body {
      fill: var(--dt-owl-body);
    }
    .wing {
      fill: var(--dt-owl-wing);
    }
    .belly {
      fill: var(--dt-owl-belly);
    }
    .beak {
      fill: var(--dt-owl-beak);
    }
    .eye {
      fill: var(--dt-owl-eye);
    }
    .pupil {
      fill: var(--dt-owl-pupil);
    }
    circle.eye[r='2.5'],
    circle.eye[r='3'] {
      stroke: none;
    }
    .line {
      fill: none;
    }
    .zzz {
      stroke: var(--ion-text-color);
    }
    .bubble {
      margin: 0;
      padding: 10px 14px;
      border-radius: var(--dt-radius-button);
      background: var(--dt-card);
      color: var(--ion-text-color);
      box-shadow: var(--dt-shadow-card);
      font-weight: 700;
    }
    .bob {
      animation: bob 3s ease-in-out infinite;
    }
    .blink {
      transform-origin: 60px 51px;
      animation: blink 4s infinite;
    }
    .wave {
      transform-origin: 94px 62px;
      animation: wave 1.2s ease-in-out 3;
    }
    .flap-left {
      transform-origin: 26px 62px;
      animation: wave 0.6s ease-in-out 4;
    }
    .flap-right {
      transform-origin: 94px 62px;
      animation: wave 0.6s ease-in-out 4 reverse;
    }
    @keyframes bob {
      50% {
        transform: translateY(-3px);
      }
    }
    @keyframes blink {
      0%,
      92%,
      100% {
        transform: scaleY(1);
      }
      96% {
        transform: scaleY(0.1);
      }
    }
    @keyframes wave {
      50% {
        transform: rotate(18deg);
      }
    }
    @media (prefers-reduced-motion: reduce) {
      .bob,
      .blink,
      .wave,
      .flap-left,
      .flap-right {
        animation: none;
      }
    }
  `,
})
export class Owl {
  readonly pose = input<OwlPose>('idle');
  readonly says = input('');
  readonly small = input(false);
}

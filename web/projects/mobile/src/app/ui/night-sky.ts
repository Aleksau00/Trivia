import { Component } from '@angular/core';

/** The moon, stars and hills behind a night card. Fills its positioned parent. Decorative. */
@Component({
  selector: 'dt-night-sky',
  host: { 'aria-hidden': 'true' },
  template: `
    <svg class="moon" viewBox="0 0 40 40">
      <path d="M26 4a17 17 0 1 0 10 27A15 15 0 0 1 26 4z" />
    </svg>
    <svg class="stars" viewBox="0 0 200 60">
      <path d="M20 8l2 6 6 2-6 2-2 6-2-6-6-2 6-2zM96 30l1.500 4.500 4.500 1.500-4.500 1.500-1.500 4.500-1.500-4.500-4.500-1.500 4.500-1.500z" />
      <circle cx="62" cy="10" r="2" />
      <circle cx="132" cy="14" r="1.500" />
      <circle cx="170" cy="44" r="2" />
    </svg>
    <svg class="hills" viewBox="0 0 320 70" preserveAspectRatio="none">
      <path class="far" d="M0 40Q70 0 150 34T320 22V70H0z" />
      <path class="near" d="M0 62Q90 30 190 54T320 48V70H0z" />
    </svg>
  `,
  styles: `
    :host {
      position: absolute;
      inset: 0;
      pointer-events: none;
    }
    svg {
      position: absolute;
    }
    .moon {
      top: 14px;
      right: 16px;
      width: 40px;
      fill: var(--dt-moon);
    }
    .stars {
      top: 8px;
      right: 56px;
      width: 160px;
      fill: var(--dt-moon);
      opacity: 0.7;
    }
    .hills {
      bottom: 0;
      left: 0;
      width: 100%;
      height: 56px;
    }
    .far {
      fill: var(--dt-night-hill);
    }
    .near {
      fill: var(--dt-night-ground);
    }
  `,
})
export class NightSky {}

import { Component, DestroyRef, inject, signal } from '@angular/core';
import { OFFICE_TIME_ZONE } from '../../core/utils/office-time';

const formatter = new Intl.DateTimeFormat('en-GB', {
  timeZone: OFFICE_TIME_ZONE,
  weekday: 'short',
  day: 'numeric',
  month: 'short',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
  hourCycle: 'h23',
});

/** The current date and time in the office (Cairo), whatever the browser's zone. */
@Component({
  selector: 'app-office-clock',
  template: `<span class="office-clock"><span class="label">Cairo time</span> <time>{{ now() }}</time></span>`,
  styles: `
    .office-clock {
      font-variant-numeric: tabular-nums;
    }
    .label {
      margin-right: 0.4em;
      opacity: 0.8;
    }
  `,
})
export class OfficeClock {
  protected readonly now = signal(formatter.format(new Date()));

  constructor() {
    const timer = setInterval(() => this.now.set(formatter.format(new Date())), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }
}

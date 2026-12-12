import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { OFFICE_TIME_ZONE, getCairoNow, utcOffsetMinutes } from '../../core/utils/office-time';

const dateFormatter = new Intl.DateTimeFormat('en-GB', {
  timeZone: OFFICE_TIME_ZONE,
  weekday: 'short',
  day: 'numeric',
  month: 'short',
});

/** Twelve hour marks; every third one is a major mark. */
const TICKS = Array.from({ length: 12 }, (_, i) => i);

/**
 * A floating clock (analog face + digital readout) showing the office's time in Cairo, whatever
 * zone the browser is in. Updates every second; the timer is cleared when the component goes away.
 */
@Component({
  selector: 'app-office-clock',
  templateUrl: './office-clock.html',
  styleUrl: './office-clock.css',
})
export class OfficeClock {
  private readonly instant = signal(new Date());

  /** `yyyy-MM-ddTHH:mm:ss` in Cairo. */
  private readonly wall = computed(() => getCairoNow(this.instant()));
  private readonly hours = computed(() => Number(this.wall().slice(11, 13)));
  private readonly minutes = computed(() => Number(this.wall().slice(14, 16)));
  private readonly seconds = computed(() => Number(this.wall().slice(17, 19)));

  protected readonly ticks = TICKS;
  protected readonly hhmm = computed(() => this.wall().slice(11, 16));
  protected readonly ss = computed(() => this.wall().slice(17, 19));
  protected readonly date = computed(() => dateFormatter.format(this.instant()));
  protected readonly offset = computed(() => {
    const minutes = utcOffsetMinutes(OFFICE_TIME_ZONE, this.instant());
    return `GMT${minutes >= 0 ? '+' : '-'}${Math.abs(minutes) / 60}`;
  });

  protected readonly hourAngle = computed(() => (this.hours() % 12) * 30 + this.minutes() * 0.5 + this.seconds() / 120);
  protected readonly minuteAngle = computed(() => this.minutes() * 6 + this.seconds() * 0.1);
  protected readonly secondAngle = computed(() => this.seconds() * 6);

  constructor() {
    const timer = setInterval(() => this.instant.set(new Date()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected rotate(angle: number): string {
    return `rotate(${Math.round(angle * 1000) / 1000} 50 50)`;
  }
}

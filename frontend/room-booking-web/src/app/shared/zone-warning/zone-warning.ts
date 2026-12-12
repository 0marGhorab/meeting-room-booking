import { Component, computed, inject } from '@angular/core';
import { BROWSER_TIME_ZONE } from '../../core/config/clock.config';
import { describeZoneDifference, getZoneOffsetDifference } from '../../core/utils/office-time';

/** Warns users whose browser is not on Cairo's UTC offset that every time on the page is Cairo time. */
@Component({
  selector: 'app-zone-warning',
  template: `
    @if (difference(); as diff) {
      <p class="zone-warning" role="note">
        Your time zone is {{ diff }} office time. All booking times are in Cairo time.
      </p>
    }
  `,
  styles: `
    .zone-warning {
      margin: 0 0 1rem;
      padding: 0.5rem 0.75rem;
      border-radius: 6px;
      background: var(--color-warning-bg);
      color: var(--color-warning);
    }
  `,
})
export class ZoneWarning {
  private readonly browserTimeZone = inject(BROWSER_TIME_ZONE);

  protected readonly difference = computed(() =>
    describeZoneDifference(getZoneOffsetDifference(new Date(), this.browserTimeZone)),
  );
}

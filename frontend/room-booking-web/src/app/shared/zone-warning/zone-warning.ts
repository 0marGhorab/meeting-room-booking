import { Component, computed, inject } from '@angular/core';
import { BROWSER_TIME_ZONE } from '../../core/config/clock.config';
import { describeZoneDifference, getZoneOffsetDifference } from '../../core/utils/office-time';

/** Warns users whose browser is not on Cairo's UTC offset that every time on the page is Cairo time. */
@Component({
  selector: 'app-zone-warning',
  template: `
    @if (difference(); as diff) {
      <p class="notice notice-warning zone-warning" role="note">
        <svg viewBox="0 0 20 20" width="18" height="18" aria-hidden="true">
          <path fill="currentColor" d="M10 1.5a8.5 8.5 0 1 1 0 17 8.5 8.5 0 0 1 0-17Zm0 2a6.5 6.5 0 1 0 0 13 6.5 6.5 0 0 0 0-13Zm.75 2.5v3.7l2.4 1.4-.75 1.3-3.15-1.85V6h1.5Z" />
        </svg>
        <span>Your time zone is {{ diff }} office time. All booking times are in Cairo time.</span>
      </p>
    }
  `,
  styles: `
    .zone-warning {
      margin-bottom: 1.1rem;
    }
    svg {
      flex: none;
      margin-top: 0.1rem;
    }
  `,
})
export class ZoneWarning {
  private readonly browserTimeZone = inject(BROWSER_TIME_ZONE);

  protected readonly difference = computed(() =>
    describeZoneDifference(getZoneOffsetDifference(new Date(), this.browserTimeZone)),
  );
}

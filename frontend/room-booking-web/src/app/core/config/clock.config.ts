import { InjectionToken } from '@angular/core';
import { getBrowserTimeZone, getCairoNow } from '../utils/office-time';

/** Returns the current Cairo office time as `yyyy-MM-ddTHH:mm:ss`. Replaced in tests to freeze "now". */
export const OFFICE_NOW = new InjectionToken<() => string>('OFFICE_NOW', {
  providedIn: 'root',
  factory: () => () => getCairoNow(),
});

/** The browser's IANA time zone. Replaced in tests to simulate users elsewhere. */
export const BROWSER_TIME_ZONE = new InjectionToken<string>('BROWSER_TIME_ZONE', {
  providedIn: 'root',
  factory: () => getBrowserTimeZone(),
});

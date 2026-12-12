/**
 * Everything in this app is Cairo office time. Booking times travel to and from the API as plain
 * strings (`2026-12-14T10:00:00`) and are never turned into a `Date`: `new Date(...)`/`toISOString()`
 * would reinterpret them in the browser's zone or shift them to UTC.
 */
export const OFFICE_TIME_ZONE = 'Africa/Cairo';

const DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;
const TIME_PATTERN = /^([01]\d|2[0-3]):[0-5]\d$/;

/** Builds the API's date-time string from a `yyyy-MM-dd` date and an `HH:mm` time. String building only. */
export function buildDateTime(date: string, time: string): string {
  if (!DATE_PATTERN.test(date) || !TIME_PATTERN.test(time)) {
    throw new Error(`Invalid date "${date}" or time "${time}"; expected yyyy-MM-dd and HH:mm.`);
  }
  return `${date}T${time}:00`;
}

/** `2026-12-14T10:00:00` → `10:00`. */
export function timeOfDay(dateTime: string): string {
  return dateTime.slice(11, 16);
}

interface WallClock {
  year: number;
  month: number;
  day: number;
  hour: number;
  minute: number;
  second: number;
}

/** The wall-clock reading of `instant` in `timeZone`. */
function wallClockIn(timeZone: string, instant: Date): WallClock {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    hourCycle: 'h23',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  }).formatToParts(instant);
  const part = (type: Intl.DateTimeFormatPartTypes) => Number(parts.find((p) => p.type === type)?.value);
  return { year: part('year'), month: part('month'), day: part('day'), hour: part('hour'), minute: part('minute'), second: part('second') };
}

const pad = (value: number) => String(value).padStart(2, '0');

/** Current Cairo time as `yyyy-MM-ddTHH:mm:ss`, comparable as a string with booking times. */
export function getCairoNow(now: Date = new Date()): string {
  const c = wallClockIn(OFFICE_TIME_ZONE, now);
  return `${c.year}-${pad(c.month)}-${pad(c.day)}T${pad(c.hour)}:${pad(c.minute)}:${pad(c.second)}`;
}

/** Today's date in Cairo as `yyyy-MM-dd` (it can differ from the browser's "today" around midnight). */
export function getCairoToday(now: Date = new Date()): string {
  return getCairoNow(now).slice(0, 10);
}

/** The UTC offset of `timeZone` at `instant`, in minutes (Cairo in winter: 120). */
export function utcOffsetMinutes(timeZone: string, instant: Date): number {
  const c = wallClockIn(timeZone, instant);
  const wallClockAsUtc = Date.UTC(c.year, c.month - 1, c.day, c.hour, c.minute, c.second);
  return Math.round((wallClockAsUtc - Math.floor(instant.getTime() / 1000) * 1000) / 60_000);
}

/** The browser's IANA time zone, e.g. `Europe/Berlin`. */
export function getBrowserTimeZone(): string {
  return Intl.DateTimeFormat().resolvedOptions().timeZone;
}

/**
 * How many minutes the browser's zone is ahead of (positive) or behind (negative) Cairo right now.
 * Compares UTC offsets at this moment, so two zones that share an offset count as the same.
 */
export function getZoneOffsetDifference(now: Date = new Date(), browserTimeZone: string = getBrowserTimeZone()): number {
  return utcOffsetMinutes(browserTimeZone, now) - utcOffsetMinutes(OFFICE_TIME_ZONE, now);
}

/** `-60` → "1 hour behind", `150` → "2 hours 30 minutes ahead of". Returns null when there is no difference. */
export function describeZoneDifference(differenceMinutes: number): string | null {
  if (differenceMinutes === 0) {
    return null;
  }
  const total = Math.abs(differenceMinutes);
  const hours = Math.floor(total / 60);
  const minutes = total % 60;
  const amount = [
    hours > 0 ? `${hours} hour${hours === 1 ? '' : 's'}` : '',
    minutes > 0 ? `${minutes} minute${minutes === 1 ? '' : 's'}` : '',
  ]
    .filter(Boolean)
    .join(' ');
  return differenceMinutes < 0 ? `${amount} behind` : `${amount} ahead of`;
}

/** `09:30` → 570. */
export function minutesOfDay(time: string): number {
  return Number(time.slice(0, 2)) * 60 + Number(time.slice(3, 5));
}

/** 90 → "1 h 30 min", 45 → "45 min", 120 → "2 h". */
export function formatDuration(totalMinutes: number): string {
  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;
  return [hours ? `${hours} h` : '', minutes ? `${minutes} min` : ''].filter(Boolean).join(' ') || '0 min';
}

/** Calendar arithmetic on a `yyyy-MM-dd` day (no time, no zone): `addDays('2026-12-31', 1)` → `2027-01-01`. */
export function addDays(date: string, days: number): string {
  const [year, month, day] = date.split('-').map(Number);
  const shifted = new Date(Date.UTC(year, month - 1, day + days));
  return `${shifted.getUTCFullYear()}-${pad(shifted.getUTCMonth() + 1)}-${pad(shifted.getUTCDate())}`;
}

const longDay = new Intl.DateTimeFormat('en-GB', { timeZone: 'UTC', weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });

/** `2026-12-14` → "Monday 14 December 2026". The day is formatted as a calendar date, never shifted by a zone. */
export function formatDay(date: string): string {
  const [year, month, day] = date.split('-').map(Number);
  return longDay.format(new Date(Date.UTC(year, month - 1, day)));
}

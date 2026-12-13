import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/**
 * Client-side copy of the API's booking rules and messages (BookingRules / BookingErrors in the
 * backend). They give instant feedback; the server stays the authority and re-checks everything.
 */
export const OPENING_TIME = '08:00';
export const CLOSING_TIME = '20:00';
export const MAX_DURATION_MINUTES = 4 * 60;
/** Bookings are made of consecutive slots of this length that start on the hour. */
export const SLOT_MINUTES = 60;
/** The most slots one booking can take (the 4-hour limit). */
export const MAX_SLOTS = MAX_DURATION_MINUTES / SLOT_MINUTES;
export const TITLE_MAX_LENGTH = 100;
export const BOOKED_BY_MAX_LENGTH = 254;
/** Exactly 4 ASCII digits, like the API (other scripts' digits are refused). */
export const PIN_PATTERN = /^[0-9]{4}$/;

export const BookingMessages = {
  titleRequired: 'Title is required.',
  bookedByRequired: 'Booked by is required.',
  startRequired: 'Start time is required.',
  endRequired: 'End time is required.',
  titleTooLong: `Title cannot be longer than ${TITLE_MAX_LENGTH} characters.`,
  bookedByTooLong: `Booked by cannot be longer than ${BOOKED_BY_MAX_LENGTH} characters.`,
  endNotAfterStart: 'End time must be after start time.',
  tooLong: 'Booking cannot be longer than 4 hours.',
  inPast: 'Booking start time cannot be in the past.',
  outsideHours: `Bookings must be between ${OPENING_TIME} and ${CLOSING_TIME}.`,
  startNotOnSlot: 'Start time must be on the hour, e.g. 09:00.',
  notWholeSlots: 'Booking must last whole hours, e.g. 09:00 to 11:00.',
  slotRequired: 'Pick a time slot.',
  pinRequired: 'PIN is required.',
  pinFormat: 'PIN must be exactly 4 digits.',
} as const;

export interface TimeErrors {
  startTime: string[];
  endTime: string[];
}

const minutes = (time: string) => Number(time.slice(0, 2)) * 60 + Number(time.slice(3, 5));
const pad = (n: number) => String(n).padStart(2, '0');
const toTime = (total: number) => `${pad(Math.floor(total / 60))}:${pad(total % 60)}`;

/** The end (`HH:mm`) of `count` consecutive slots starting at `start` (one slot by default). */
export function slotEnd(start: string, count = 1): string {
  return toTime(minutes(start) + count * SLOT_MINUTES);
}

/** How many slots fit from `start` to `end` (`HH:mm`). */
export function slotCount(start: string, end: string): number {
  return (minutes(end) - minutes(start)) / SLOT_MINUTES;
}

/** Every slot start of a working day: 08:00, 09:00, ..., 19:00 (the last slot ends at closing time). */
export const SLOT_STARTS: readonly string[] = Array.from(
  { length: (minutes(CLOSING_TIME) - minutes(OPENING_TIME)) / SLOT_MINUTES },
  (_, i) => toTime(minutes(OPENING_TIME) + i * SLOT_MINUTES),
);

/** The start of the slot `now` (`yyyy-MM-ddTHH:mm:ss`) falls in, e.g. `…T10:00:00` at 10:06. */
export function currentSlotStart(now: string): string {
  const slot = Math.floor(minutes(now.slice(11, 16)) / SLOT_MINUTES) * SLOT_MINUTES;
  return `${now.slice(0, 10)}T${toTime(slot)}:00`;
}

/**
 * The slots of `date` that can still be booked at `now` (Cairo time): those that have not ended yet,
 * so the hour already under way is included (at 10:06, 10:00 is offered).
 */
export function upcomingSlots(date: string, now: string): string[] {
  const earliest = currentSlotStart(now);
  return SLOT_STARTS.filter((start) => `${date}T${start}:00` >= earliest);
}

/**
 * Every rule broken by a start/end pair (`HH:mm`) on `date` (`yyyy-MM-dd`), given the current
 * Cairo time `now` (`yyyy-MM-ddTHH:mm:ss`). Like the API it reports all problems at once, and
 * skips a rule that only makes sense once another one passes (no duration check if end <= start,
 * no "not whole hours" message for a booking that is already too long).
 */
export function checkBookingTimes(date: string, start: string, end: string, now: string): TimeErrors {
  const errors: TimeErrors = { startTime: [], endTime: [] };

  if (start) {
    // The hour under way is still bookable; anything starting before it is in the past.
    if (`${date}T${start}:00` < currentSlotStart(now)) {
      errors.startTime.push(BookingMessages.inPast);
    }
    if (minutes(start) % SLOT_MINUTES !== 0) {
      errors.startTime.push(BookingMessages.startNotOnSlot);
    }
    if (start < OPENING_TIME || start >= CLOSING_TIME) {
      errors.startTime.push(BookingMessages.outsideHours);
    }
  }

  if (end && (end <= OPENING_TIME || end > CLOSING_TIME)) {
    errors.endTime.push(BookingMessages.outsideHours);
  }

  if (start && end) {
    const duration = minutes(end) - minutes(start);
    if (duration <= 0) {
      errors.endTime.push(BookingMessages.endNotAfterStart);
    } else if (duration > MAX_DURATION_MINUTES) {
      errors.endTime.push(BookingMessages.tooLong);
    } else if (duration % SLOT_MINUTES !== 0) {
      errors.endTime.push(BookingMessages.notWholeSlots);
    }
  }

  return errors;
}

/** Like `Validators.required`, but also rejects text that is only spaces (the API trims it). */
export const requiredText: ValidatorFn = (control: AbstractControl<string | null>): ValidationErrors | null =>
  (control.value ?? '').trim() === '' ? { required: true } : null;

/** Group validator for the booking form: puts the time rule errors on `{ times: TimeErrors }`. */
export function bookingTimesValidator(getDate: (group: AbstractControl) => string, getNow: () => string): ValidatorFn {
  return (group: AbstractControl): ValidationErrors | null => {
    const start: string = group.get('startTime')?.value ?? '';
    const end: string = group.get('endTime')?.value ?? '';
    const times = checkBookingTimes(getDate(group), start, end, getNow());
    return times.startTime.length || times.endTime.length ? { times } : null;
  };
}

import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/**
 * Client-side copy of the API's booking rules and messages (BookingRules / BookingErrors in the
 * backend). They give instant feedback; the server stays the authority and re-checks everything.
 */
export const OPENING_TIME = '08:00';
export const CLOSING_TIME = '20:00';
export const MAX_DURATION_MINUTES = 4 * 60;
export const SLOT_MINUTES = 30;
export const TITLE_MAX_LENGTH = 100;
export const BOOKED_BY_MAX_LENGTH = 254;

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
} as const;

export interface TimeErrors {
  startTime: string[];
  endTime: string[];
}

const minutes = (time: string) => Number(time.slice(0, 2)) * 60 + Number(time.slice(3, 5));

/**
 * Every rule broken by a start/end pair (`HH:mm`) on `date` (`yyyy-MM-dd`), given the current
 * Cairo time `now` (`yyyy-MM-ddTHH:mm:ss`). Like the API it reports all problems at once, and
 * skips a rule that only makes sense once another one passes (no duration check if end <= start).
 */
export function checkBookingTimes(date: string, start: string, end: string, now: string): TimeErrors {
  const errors: TimeErrors = { startTime: [], endTime: [] };

  if (start) {
    if (`${date}T${start}:00` < now) {
      errors.startTime.push(BookingMessages.inPast);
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

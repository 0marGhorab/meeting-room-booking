import { Component, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { OFFICE_NOW } from '../../../core/config/clock.config';
import { ApiError } from '../../../core/models/api-error';
import { Booking } from '../../../core/models/booking';
import { BookingService } from '../../../core/services/booking.service';
import { toApiError } from '../../../core/utils/api-error';
import { buildDateTime, formatDuration, minutesOfDay, timeOfDay } from '../../../core/utils/office-time';
import { ZoneWarning } from '../../../shared/zone-warning/zone-warning';
import {
  BOOKED_BY_MAX_LENGTH,
  BookingMessages,
  CLOSING_TIME,
  PIN_PATTERN,
  MAX_SLOTS,
  OPENING_TIME,
  TITLE_MAX_LENGTH,
  TimeErrors,
  bookingTimesValidator,
  requiredText,
  slotCount,
  slotEnd,
  upcomingSlots,
} from './booking-rules';

const TIME_PATTERN = /^([01]\d|2[0-3]):[0-5]\d$/;

/** One bookable hour in the slot picker. */
export interface Slot {
  start: string;
  end: string;
  booked: boolean;
}

type Field = 'title' | 'bookedBy' | 'startTime' | 'endTime' | 'pin';
const FIELDS: readonly Field[] = ['title', 'bookedBy', 'startTime', 'endTime', 'pin'];

const REQUIRED_MESSAGES: Record<Field, string> = {
  title: BookingMessages.titleRequired,
  bookedBy: BookingMessages.bookedByRequired,
  startTime: BookingMessages.slotRequired,
  endTime: BookingMessages.slotRequired,
  pin: BookingMessages.pinRequired,
};

/**
 * Books the room for the selected day. The time is 1 to 4 consecutive 1-hour slots picked from the
 * day's remaining slots (08:00 to 19:00 starts); times are shown and sent as Cairo office time.
 */
@Component({
  selector: 'app-booking-form',
  imports: [ReactiveFormsModule, ZoneWarning],
  templateUrl: './booking-form.html',
  styleUrl: './booking-form.css',
})
export class BookingForm {
  private readonly bookingService = inject(BookingService);
  private readonly officeNow = inject(OFFICE_NOW);
  private readonly destroyRef = inject(DestroyRef);

  readonly roomId = input.required<number>();
  /** The selected day, `yyyy-MM-dd`. */
  readonly date = input.required<string>();
  /** Optional `HH:mm` times to prefill, e.g. from a room suggestion. */
  readonly initialStart = input<string | undefined>();
  readonly initialEnd = input<string | undefined>();
  /** The day's bookings, so taken slots can be shown as booked. */
  readonly bookings = input<readonly Booking[]>([]);
  /** A booking was created. */
  readonly created = output<Booking>();
  /** The schedule is out of date (e.g. after a 409): the page should reload it. */
  readonly refreshNeeded = output<void>();

  protected readonly opening = OPENING_TIME;
  protected readonly closing = CLOSING_TIME;
  protected readonly maxSlots = MAX_SLOTS;

  protected readonly form = inject(FormBuilder).nonNullable.group(
    {
      title: ['', [requiredText, Validators.maxLength(TITLE_MAX_LENGTH)]],
      bookedBy: ['', [requiredText, Validators.maxLength(BOOKED_BY_MAX_LENGTH)]],
      startTime: ['', Validators.required],
      endTime: ['', Validators.required],
      pin: ['', [Validators.required, Validators.pattern(PIN_PATTERN)]],
    },
    { validators: bookingTimesValidator(() => this.validatedDate, () => this.officeNow()) },
  );

  /** The day the time rules check against; copied from `date` because the form validates before inputs are set. */
  private validatedDate = '';

  protected readonly submitting = signal(false);
  protected readonly banner = signal<ApiError | null>(null);
  protected readonly success = signal<string | null>(null);
  /** Shown after trying to grow the selection past the 4-hour limit. */
  protected readonly limitReached = signal(false);

  constructor() {
    // The "not in the past" rule depends on the selected day: re-check when it changes.
    effect(() => {
      this.validatedDate = this.date();
      this.form.updateValueAndValidity();
    });

    effect(() => {
      // Prefilled times (e.g. from a room suggestion) select those slots; without a usable end, one slot.
      const startTime = this.initialStart();
      const end = this.initialEnd();
      if (startTime && TIME_PATTERN.test(startTime)) {
        const endTime = end && TIME_PATTERN.test(end) && end > startTime ? end : slotEnd(startTime);
        this.form.patchValue({ startTime, endTime });
      }
    });
  }

  /** The day's slots that have not started yet; slots taken by a booking are marked as booked. */
  protected slots(): Slot[] {
    const date = this.date();
    const taken = this.bookings()
      .filter((booking) => booking.startTime.startsWith(date))
      .map((booking) => ({ start: timeOfDay(booking.startTime), end: timeOfDay(booking.endTime) }));

    return upcomingSlots(date, this.officeNow()).map((start) => {
      const end = slotEnd(start);
      return { start, end, booked: taken.some((booking) => booking.start < end && booking.end > start) };
    });
  }

  protected isSelected(slot: Slot): boolean {
    const { startTime, endTime } = this.form.getRawValue();
    return !!startTime && !!endTime && slot.start >= startTime && slot.end <= endTime;
  }

  /** "10:00–12:00 · 2 h" for the selected range, or null when nothing is selected. */
  /** Keeps only digits as the PIN is typed (the field also has maxlength 4). */
  protected onPinInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const digits = input.value.replace(/[^0-9]/g, '').slice(0, 4);
    if (digits !== input.value) {
      input.value = digits;
      this.form.controls.pin.setValue(digits);
    }
  }

  protected selectionLabel(): string | null {
    const { startTime, endTime } = this.form.getRawValue();
    if (!startTime || !endTime) {
      return null;
    }
    const duration = minutesOfDay(endTime) - minutesOfDay(startTime);
    return duration > 0 ? `${startTime}–${endTime} · ${formatDuration(duration)}` : `${startTime}–${endTime}`;
  }

  /**
   * A click on a slot: starts a selection; a slot right before or after the selection extends it (up
   * to 4 hours); the first or last selected slot shrinks it (the only one clears it); any other slot
   * starts a new selection there. Booked slots are disabled, so a selection never spans a booking.
   */
  protected pick(start: string): void {
    const { startTime, endTime } = this.form.getRawValue();
    const end = slotEnd(start);
    this.limitReached.set(false);

    let range: [string, string] | null = [start, end];
    if (startTime && endTime) {
      if (start === startTime && end === endTime) {
        range = null;
      } else if (start === startTime) {
        range = [end, endTime];
      } else if (end === endTime) {
        range = [startTime, start];
      } else if (end === startTime || start === endTime) {
        const grown: [string, string] = end === startTime ? [start, endTime] : [startTime, end];
        if (slotCount(...grown) > MAX_SLOTS) {
          this.limitReached.set(true);
          return;
        }
        range = grown;
      }
    }

    this.form.patchValue({ startTime: range?.[0] ?? '', endTime: range?.[1] ?? '' });
    this.form.controls.startTime.markAsTouched();
    this.form.controls.endTime.markAsTouched();
  }

  /** The time messages of both fields under the slot picker, without repeats. */
  protected slotErrors(): string[] {
    const messages = [...this.errorsFor('startTime'), ...this.errorsFor('endTime')];
    return messages.filter((message, index) => messages.indexOf(message) === index);
  }

  protected showSlotErrors(): boolean {
    return this.showErrors('startTime') || this.showErrors('endTime');
  }

  /** Every message for a field: its own validators, the time rules and the server's 400. */
  protected errorsFor(field: Field): string[] {
    const control = this.form.controls[field];
    const messages: string[] = [];
    if (control.hasError('required')) {
      messages.push(REQUIRED_MESSAGES[field]);
    }
    if (control.hasError('pattern')) {
      messages.push(BookingMessages.pinFormat);
    }
    if (control.hasError('maxlength')) {
      messages.push(field === 'title' ? BookingMessages.titleTooLong : BookingMessages.bookedByTooLong);
    }
    if (field === 'startTime' || field === 'endTime') {
      const times = this.form.getError('times') as TimeErrors | null;
      messages.push(...(times?.[field] ?? []));
    }
    messages.push(...((control.getError('server') as string[] | null) ?? []));
    return messages;
  }

  protected showErrors(field: Field): boolean {
    const control = this.form.controls[field];
    return (control.touched || control.dirty || control.hasError('server')) && this.errorsFor(field).length > 0;
  }

  protected submit(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }

    const { title, bookedBy, startTime, endTime, pin } = this.form.getRawValue();
    this.submitting.set(true);
    this.banner.set(null);
    this.success.set(null);

    this.bookingService
      .create({
        roomId: this.roomId(),
        title,
        bookedBy,
        startTime: buildDateTime(this.date(), startTime),
        endTime: buildDateTime(this.date(), endTime),
        pin,
      })
      .subscribe({
        next: (booking) => {
          this.submitting.set(false);
          this.form.reset();
          this.success.set(
            `Booked "${booking.title}", ${timeOfDay(booking.startTime)}–${timeOfDay(booking.endTime)}. Keep your PIN: you need it to cancel.`,
          );
          this.created.emit(booking);
        },
        error: (error: unknown) => {
          this.submitting.set(false);
          this.handleError(toApiError(error));
        },
      });
  }

  private handleError(error: ApiError): void {
    // The typed values are always kept so the user only has to change what is wrong.
    const unmapped: string[] = [];
    for (const [key, messages] of Object.entries(error.fieldErrors ?? {})) {
      if ((FIELDS as readonly string[]).includes(key)) {
        const control = this.form.controls[key as Field];
        control.setErrors({ ...control.errors, server: messages });
        control.markAsTouched();
      } else {
        unmapped.push(...messages);
      }
    }

    const message = unmapped.length ? `${error.message} ${unmapped.join(' ')}` : error.message;
    this.banner.set({ ...error, message });

    if (error.status === 404 || error.status === 409) {
      // Someone else booked or removed something: show the current schedule.
      this.refreshNeeded.emit();
    }
  }
}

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
  OPENING_TIME,
  SLOT_MINUTES,
  TITLE_MAX_LENGTH,
  TimeErrors,
  bookingTimesValidator,
  requiredText,
} from './booking-rules';

const TIME_PATTERN = /^([01]\d|2[0-3]):[0-5]\d$/;

type Field = 'title' | 'bookedBy' | 'startTime' | 'endTime';
const FIELDS: readonly Field[] = ['title', 'bookedBy', 'startTime', 'endTime'];

const REQUIRED_MESSAGES: Record<Field, string> = {
  title: BookingMessages.titleRequired,
  bookedBy: BookingMessages.bookedByRequired,
  startTime: BookingMessages.startRequired,
  endTime: BookingMessages.endRequired,
};

/** Books the room for the selected day. Times are entered and sent as Cairo office time. */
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
  /** A booking was created. */
  readonly created = output<Booking>();
  /** The schedule is out of date (e.g. after a 409): the page should reload it. */
  readonly refreshNeeded = output<void>();

  protected readonly opening = OPENING_TIME;
  protected readonly closing = CLOSING_TIME;
  protected readonly step = SLOT_MINUTES * 60;

  protected readonly form = inject(FormBuilder).nonNullable.group(
    {
      title: ['', [requiredText, Validators.maxLength(TITLE_MAX_LENGTH)]],
      bookedBy: ['', [requiredText, Validators.maxLength(BOOKED_BY_MAX_LENGTH)]],
      startTime: ['', Validators.required],
      endTime: ['', Validators.required],
    },
    { validators: bookingTimesValidator(() => this.validatedDate, () => this.officeNow()) },
  );

  /** The day the time rules check against; copied from `date` because the form validates before inputs are set. */
  private validatedDate = '';

  protected readonly submitting = signal(false);
  protected readonly banner = signal<ApiError | null>(null);
  protected readonly success = signal<string | null>(null);

  constructor() {
    // The "not in the past" rule depends on the selected day: re-check when it changes.
    effect(() => {
      this.validatedDate = this.date();
      this.form.updateValueAndValidity();
    });

    effect(() => {
      const startTime = this.initialStart();
      const endTime = this.initialEnd();
      if (startTime && TIME_PATTERN.test(startTime)) this.form.controls.startTime.setValue(startTime);
      if (endTime && TIME_PATTERN.test(endTime)) this.form.controls.endTime.setValue(endTime);
    });
  }

  /** "1 h 30 min" while the chosen times make a valid range, otherwise null. */
  protected durationLabel(): string | null {
    const { startTime, endTime } = this.form.getRawValue();
    if (!startTime || !endTime || this.form.hasError('times')) {
      return null;
    }
    return formatDuration(minutesOfDay(endTime) - minutesOfDay(startTime));
  }

  /** Every message for a field: its own validators, the time rules and the server's 400. */
  protected errorsFor(field: Field): string[] {
    const control = this.form.controls[field];
    const messages: string[] = [];
    if (control.hasError('required')) {
      messages.push(REQUIRED_MESSAGES[field]);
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

    const { title, bookedBy, startTime, endTime } = this.form.getRawValue();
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
      })
      .subscribe({
        next: (booking) => {
          this.submitting.set(false);
          this.form.reset();
          this.success.set(`Booked "${booking.title}", ${timeOfDay(booking.startTime)}–${timeOfDay(booking.endTime)}.`);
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

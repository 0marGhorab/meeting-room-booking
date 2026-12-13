import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { OFFICE_NOW } from '../../../core/config/clock.config';
import { ApiError } from '../../../core/models/api-error';
import { Room } from '../../../core/models/room';
import { RoomService } from '../../../core/services/room.service';
import { toApiError } from '../../../core/utils/api-error';
import { roomTone } from '../../../shared/room-tone';
import {
  BookingMessages,
  TimeErrors,
  bookingTimesValidator,
  slotEnd,
  upcomingSlots,
} from '../../schedule/booking-form/booking-rules';

export const MAX_ATTENDEES = 1000;

/** The search the results belong to, so "Book it" opens the room with the same day and times. */
interface Search {
  date: string;
  startTime: string;
  endTime: string;
  attendees: number;
}

type Result = { search: Search; rooms: Room[] };

/**
 * A floating "Find a room" button. The user picks a day, a 1-hour slot and the number of people;
 * the API returns the free rooms that fit, best fit (smallest room) first, and the best one is suggested.
 */
@Component({
  selector: 'app-room-suggestion',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './room-suggestion.html',
  styleUrl: './room-suggestion.css',
  host: { '(document:keydown.escape)': 'close()' },
})
export class RoomSuggestion {
  private readonly roomService = inject(RoomService);
  private readonly officeNow = inject(OFFICE_NOW);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly slotEnd = slotEnd;
  protected readonly maxAttendees = MAX_ATTENDEES;
  protected readonly tone = roomTone;

  protected readonly open = signal(false);
  protected readonly searching = signal(false);
  protected readonly result = signal<Result | null>(null);
  protected readonly error = signal<ApiError | null>(null);

  protected readonly form = inject(FormBuilder).nonNullable.group(
    {
      date: [this.officeNow().slice(0, 10), Validators.required],
      startTime: ['', Validators.required],
      endTime: ['', Validators.required],
      attendees: [2, [Validators.required, Validators.min(1), Validators.max(MAX_ATTENDEES)]],
    },
    { validators: bookingTimesValidator((group) => String(group.get('date')?.value ?? ''), () => this.officeNow()) },
  );

  constructor() {
    // The end always follows from the picked slot.
    this.form.controls.startTime.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((start) => this.form.controls.endTime.setValue(start ? slotEnd(start) : ''));
  }

  /** The chosen day's slots that have not started yet (never before 08:00 or after the 19:00 slot). */
  protected slotOptions(): string[] {
    return upcomingSlots(this.form.controls.date.value, this.officeNow());
  }

  protected toggle(): void {
    this.open.update((open) => !open);
  }

  protected close(): void {
    this.open.set(false);
  }

  /** Every client-side problem with the search, in field order, shown above the button. */
  protected problems(): string[] {
    const { date, startTime, endTime, attendees } = this.form.controls;
    const times = this.form.getError('times') as TimeErrors | null;
    return [
      ...(date.hasError('required') ? ['Day is required.'] : []),
      ...(startTime.hasError('required') || endTime.hasError('required') ? [BookingMessages.slotRequired] : []),
      ...(times?.startTime ?? []),
      ...(times?.endTime ?? []),
      ...(attendees.invalid ? [`Number of people must be between 1 and ${MAX_ATTENDEES}.`] : []),
    ].filter((message, index, all) => all.indexOf(message) === index);
  }

  protected search(): void {
    if (this.form.invalid || this.searching()) {
      this.form.markAllAsTouched();
      return;
    }

    const search: Search = this.form.getRawValue();
    this.searching.set(true);
    this.error.set(null);
    this.result.set(null);

    this.roomService
      .findAvailable(search.date, search.startTime, search.endTime, search.attendees)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (rooms) => {
          this.searching.set(false);
          this.result.set({ search, rooms });
        },
        error: (error: unknown) => {
          this.searching.set(false);
          const apiError = toApiError(error);
          // A 400 names the broken rule per field; show those messages rather than the generic one.
          const details = Object.values(apiError.fieldErrors ?? {}).flat();
          this.error.set(details.length ? { ...apiError, message: details.join(' ') } : apiError);
        },
      });
  }

  protected bookingLink(search: Search): Record<string, string> {
    return { date: search.date, start: search.startTime, end: search.endTime };
  }
}

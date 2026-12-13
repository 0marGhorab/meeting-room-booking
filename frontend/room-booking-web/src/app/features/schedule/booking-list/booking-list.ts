import { Component, DestroyRef, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Booking } from '../../../core/models/booking';
import { LoadState } from '../../../core/models/load-state';
import { BookingService } from '../../../core/services/booking.service';
import { toApiError } from '../../../core/utils/api-error';
import { formatDuration, minutesOfDay, timeOfDay } from '../../../core/utils/office-time';
import { BookingMessages, PIN_PATTERN } from '../booking-form/booking-rules';
import { ErrorPanel } from '../../../shared/error-panel/error-panel';

const DAY_START = 8 * 60;
const DAY_LENGTH = 12 * 60;

/**
 * A room's bookings for one day, in the order the API returns them (by start time). Each can be
 * cancelled with the 4-digit PIN chosen when it was booked.
 */
@Component({
  selector: 'app-booking-list',
  imports: [RouterLink, ErrorPanel],
  templateUrl: './booking-list.html',
  styleUrl: './booking-list.css',
})
export class BookingList {
  private readonly bookingService = inject(BookingService);
  private readonly destroyRef = inject(DestroyRef);

  readonly state = input.required<LoadState<Booking[]>>();
  readonly retry = output<void>();
  /** A booking was cancelled (or was already gone): the page should reload the schedule. */
  readonly changed = output<void>();

  /** The booking whose "Are you sure?" panel is open. */
  protected readonly confirmingId = signal<number | null>(null);
  /** The booking being cancelled right now. */
  protected readonly cancellingId = signal<number | null>(null);
  protected readonly cancelError = signal<{ bookingId: number; message: string } | null>(null);
  /** The PIN typed in the open confirm panel, and the reason it was refused. */
  protected readonly pin = signal('');
  protected readonly pinError = signal<string | null>(null);

  protected readonly timeOfDay = timeOfDay;
  protected readonly hourMarks = ['08', '10', '12', '14', '16', '18', '20'];

  /** Bookings drawn on the 08:00–20:00 bar, as percentages of the working day. */
  protected readonly segments = computed(() => {
    const state = this.state();
    if (state.status !== 'loaded') {
      return [];
    }
    return state.data.map((booking) => {
      const start = minutesOfDay(timeOfDay(booking.startTime)) - DAY_START;
      const end = minutesOfDay(timeOfDay(booking.endTime)) - DAY_START;
      return { id: booking.id, title: booking.title, left: (start / DAY_LENGTH) * 100, width: ((end - start) / DAY_LENGTH) * 100 };
    });
  });

  /** Booked minutes of the working day, for the "free" summary above the bar. */
  protected readonly bookedMinutes = computed(() => {
    const state = this.state();
    return state.status === 'loaded'
      ? state.data.reduce((sum, b) => sum + minutesOfDay(timeOfDay(b.endTime)) - minutesOfDay(timeOfDay(b.startTime)), 0)
      : 0;
  });
  protected readonly freeLabel = computed(() => formatDuration(DAY_LENGTH - this.bookedMinutes()));

  protected duration(booking: Booking): string {
    return formatDuration(minutesOfDay(timeOfDay(booking.endTime)) - minutesOfDay(timeOfDay(booking.startTime)));
  }

  protected initials(name: string): string {
    const words = name.replace(/@.*/, '').split(/[\s._-]+/).filter(Boolean);
    return words.slice(0, 2).map((word) => word.charAt(0).toUpperCase()).join('') || '?';
  }

  protected askToCancel(booking: Booking): void {
    this.cancelError.set(null);
    this.pin.set('');
    this.pinError.set(null);
    this.confirmingId.set(booking.id);
  }

  /** Keeps only digits as the PIN is typed. */
  protected onPinInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const digits = input.value.replace(/[^0-9]/g, '').slice(0, 4);
    input.value = digits;
    this.pin.set(digits);
    this.pinError.set(null);
  }

  protected keep(): void {
    this.confirmingId.set(null);
  }

  protected confirmCancel(booking: Booking): void {
    if (!PIN_PATTERN.test(this.pin())) {
      this.pinError.set(BookingMessages.pinFormat);
      return;
    }

    this.cancellingId.set(booking.id);
    this.bookingService
      .cancel(booking.id, this.pin())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.cancellingId.set(null);
          this.confirmingId.set(null);
          this.changed.emit();
        },
        error: (error: unknown) => {
          const apiError = toApiError(error);
          this.cancellingId.set(null);
          if (apiError.status === 400 || apiError.status === 403 || apiError.status === 429) {
            // Wrong, malformed or too many PINs: keep the panel open so the user can try again.
            this.pin.set('');
            this.pinError.set(apiError.fieldErrors?.['pin']?.join(' ') ?? apiError.message);
            return;
          }
          this.confirmingId.set(null);
          this.cancelError.set({ bookingId: booking.id, message: apiError.message });
          if (apiError.status === 404) {
            // Someone else already removed it: show the current schedule.
            this.changed.emit();
          }
        },
      });
  }
}

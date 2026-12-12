import { Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Booking } from '../../../core/models/booking';
import { LoadState } from '../../../core/models/load-state';
import { BookingService } from '../../../core/services/booking.service';
import { toApiError } from '../../../core/utils/api-error';
import { timeOfDay } from '../../../core/utils/office-time';
import { ErrorPanel } from '../../../shared/error-panel/error-panel';

/** A room's bookings for one day, in the order the API returns them (by start time), each cancellable. */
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

  protected readonly timeOfDay = timeOfDay;

  protected askToCancel(booking: Booking): void {
    this.cancelError.set(null);
    this.confirmingId.set(booking.id);
  }

  protected keep(): void {
    this.confirmingId.set(null);
  }

  protected confirmCancel(booking: Booking): void {
    this.cancellingId.set(booking.id);
    this.bookingService
      .cancel(booking.id)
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

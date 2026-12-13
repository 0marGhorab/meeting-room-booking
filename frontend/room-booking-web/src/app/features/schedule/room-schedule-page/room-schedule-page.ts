import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable, Subject, catchError, map, merge, of, startWith, switchMap } from 'rxjs';
import { Booking } from '../../../core/models/booking';
import { LoadState } from '../../../core/models/load-state';
import { Room } from '../../../core/models/room';
import { RoomService } from '../../../core/services/room.service';
import { toApiError } from '../../../core/utils/api-error';
import { addDays, formatDay, getCairoToday } from '../../../core/utils/office-time';
import { roomTone } from '../../../shared/room-tone';
import { BookingForm } from '../booking-form/booking-form';
import { BookingList } from '../booking-list/booking-list';

const DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

/** `/rooms/:id?date=yyyy-MM-dd`: one room's bookings for a day, and the booking form. */
@Component({
  selector: 'app-room-schedule-page',
  imports: [RouterLink, BookingList, BookingForm],
  templateUrl: './room-schedule-page.html',
  styleUrl: './room-schedule-page.css',
})
export class RoomSchedulePage {
  private readonly roomService = inject(RoomService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  /** Route param `:id`. */
  readonly id = input.required<string>();
  /** Query param `?date=`; a missing or malformed value means today in Cairo. */
  readonly date = input<string | undefined>();
  /** Optional `?start=HH:mm&end=HH:mm`, e.g. from a room suggestion: prefilled in the booking form. */
  readonly start = input<string | undefined>();
  readonly end = input<string | undefined>();

  protected readonly roomId = computed(() => Number(this.id()));
  protected readonly selectedDate = computed(() => {
    const date = this.date();
    return date && DATE_PATTERN.test(date) ? date : getCairoToday();
  });
  protected readonly dayLabel = computed(() => formatDay(this.selectedDate()));
  protected readonly isToday = computed(() => this.selectedDate() === getCairoToday());

  private readonly rooms = signal<Room[]>([]);
  protected readonly room = computed(() => this.rooms().find((room) => room.id === this.roomId()) ?? null);
  protected readonly roomName = computed(() => this.room()?.name ?? null);
  protected readonly tone = computed(() => roomTone(this.roomId()));

  protected readonly bookings = signal<LoadState<Booking[]>>({ status: 'loading' });
  /** The loaded bookings (empty while loading or on error), so the form can mark taken slots. */
  protected readonly dayBookings = computed(() => {
    const state = this.bookings();
    return state.status === 'loaded' ? state.data : [];
  });
  protected readonly roomNotFound = computed(() => {
    const state = this.bookings();
    return state.status === 'error' && state.error.status === 404;
  });

  private readonly reload$ = new Subject<void>();

  constructor() {
    const request = computed(() => ({ roomId: this.roomId(), date: this.selectedDate() }));

    // switchMap drops the previous request when the room or date changes, so a slow, stale
    // response can never overwrite the schedule of the day the user is looking at now.
    merge(toObservable(request), this.reload$.pipe(map(() => request())))
      .pipe(
        switchMap(({ roomId, date }) => this.loadBookings(roomId, date)),
        takeUntilDestroyed(),
      )
      .subscribe((state) => this.bookings.set(state));

    this.roomService
      .getRooms()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (rooms) => this.rooms.set(rooms),
        // The name is only a nicety; the page falls back to "Room {id}".
        error: () => this.rooms.set([]),
      });
  }

  /** Reloads the schedule, e.g. after a booking was created or cancelled. */
  reload(): void {
    this.reload$.next();
  }

  protected onDateChange(event: Event): void {
    const date = (event.target as HTMLInputElement).value;
    if (DATE_PATTERN.test(date)) {
      this.goTo(date);
    }
  }

  protected shiftDay(days: number): void {
    this.goTo(addDays(this.selectedDate(), days));
  }

  protected goToToday(): void {
    this.goTo(getCairoToday());
  }

  private goTo(date: string): void {
    // Prefilled times belong to the suggestion's day; drop them when the user picks another day.
    void this.router.navigate([], { relativeTo: this.route, queryParams: { date, start: null, end: null }, queryParamsHandling: 'merge' });
  }

  private loadBookings(roomId: number, date: string): Observable<LoadState<Booking[]>> {
    return this.roomService.getBookings(roomId, date).pipe(
      map((data): LoadState<Booking[]> => ({ status: 'loaded', data })),
      catchError((error: unknown) => of<LoadState<Booking[]>>({ status: 'error', error: toApiError(error) })),
      startWith<LoadState<Booking[]>>({ status: 'loading' }),
    );
  }
}

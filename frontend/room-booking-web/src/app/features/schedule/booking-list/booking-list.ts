import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Booking } from '../../../core/models/booking';
import { LoadState } from '../../../core/models/load-state';
import { timeOfDay } from '../../../core/utils/office-time';
import { ErrorPanel } from '../../../shared/error-panel/error-panel';

/** A room's bookings for one day, in the order the API returns them (by start time). */
@Component({
  selector: 'app-booking-list',
  imports: [RouterLink, ErrorPanel],
  templateUrl: './booking-list.html',
  styleUrl: './booking-list.css',
})
export class BookingList {
  readonly state = input.required<LoadState<Booking[]>>();
  readonly retry = output<void>();

  protected readonly timeOfDay = timeOfDay;
}

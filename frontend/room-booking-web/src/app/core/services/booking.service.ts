import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../config/api.config';
import { Booking, CreateBookingRequest } from '../models/booking';

@Injectable({ providedIn: 'root' })
export class BookingService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  create(request: CreateBookingRequest): Observable<Booking> {
    return this.http.post<Booking>(`${this.baseUrl}/api/bookings`, request);
  }

  cancel(bookingId: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/api/bookings/${bookingId}`);
  }
}

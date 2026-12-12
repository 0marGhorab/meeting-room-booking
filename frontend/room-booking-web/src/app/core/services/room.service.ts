import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../config/api.config';
import { Booking } from '../models/booking';
import { Room } from '../models/room';

@Injectable({ providedIn: 'root' })
export class RoomService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  getRooms(): Observable<Room[]> {
    return this.http.get<Room[]>(`${this.baseUrl}/api/rooms`);
  }

  /** A room's bookings on one Cairo office day (`yyyy-MM-dd`), ordered by start time. */
  getBookings(roomId: number, date: string): Observable<Booking[]> {
    const params = new HttpParams().set('date', date);
    return this.http.get<Booking[]>(`${this.baseUrl}/api/rooms/${roomId}/bookings`, { params });
  }
}

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../config/api.config';
import { CreateBookingRequest } from '../models/booking';
import { BookingService } from './booking.service';
import { RoomService } from './room.service';

describe('API services', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: 'http://api.test' }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  describe('RoomService', () => {
    it('getRooms() calls GET /api/rooms', () => {
      let result: unknown;
      TestBed.inject(RoomService).getRooms().subscribe((rooms) => (result = rooms));

      const request = http.expectOne('http://api.test/api/rooms');
      expect(request.request.method).toBe('GET');
      request.flush([{ id: 1, name: 'Nile', capacity: 8, floor: 1 }]);

      expect(result).toEqual([{ id: 1, name: 'Nile', capacity: 8, floor: 1 }]);
    });

    it('getBookings() calls GET /api/rooms/{id}/bookings with the date query param', () => {
      TestBed.inject(RoomService).getBookings(3, '2026-12-14').subscribe();

      const request = http.expectOne((r) => r.url === 'http://api.test/api/rooms/3/bookings');
      expect(request.request.method).toBe('GET');
      expect(request.request.params.get('date')).toBe('2026-12-14');
      expect(request.request.urlWithParams).toBe('http://api.test/api/rooms/3/bookings?date=2026-12-14');
      request.flush([]);
    });
  });

  it('RoomService.findAvailable() calls GET /api/rooms/available with the slot and group size', () => {
    TestBed.inject(RoomService).findAvailable('2026-12-14', '09:00', '10:30', 6).subscribe();

    const request = http.expectOne((r) => r.url === 'http://api.test/api/rooms/available');
    expect(request.request.method).toBe('GET');
    expect(request.request.urlWithParams).toBe(
      'http://api.test/api/rooms/available?date=2026-12-14&startTime=09:00&endTime=10:30&attendees=6',
    );
    request.flush([]);
  });

  describe('BookingService', () => {
    it('create() POSTs the request body to /api/bookings', () => {
      const body: CreateBookingRequest = {
        roomId: 1,
        title: 'Sprint planning',
        bookedBy: 'test.user@example.com',
        startTime: '2026-12-14T10:00:00',
        endTime: '2026-12-14T11:00:00',
        pin: '0427',
      };
      TestBed.inject(BookingService).create(body).subscribe();

      const request = http.expectOne('http://api.test/api/bookings');
      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual(body);
      request.flush({ id: 7, ...body, createdAt: '2026-12-12T09:00:00' }, { status: 201, statusText: 'Created' });
    });

    it('cancel() DELETEs /api/bookings/{id} with the PIN in a header, not the URL', () => {
      let completed = false;
      TestBed.inject(BookingService).cancel(7, '0427').subscribe({ complete: () => (completed = true) });

      const request = http.expectOne('http://api.test/api/bookings/7');
      expect(request.request.method).toBe('DELETE');
      expect(request.request.headers.get('X-Booking-Pin')).toBe('0427');
      expect(request.request.urlWithParams).not.toContain('0427');
      request.flush(null, { status: 204, statusText: 'No Content' });

      expect(completed).toBe(true);
    });
  });
});

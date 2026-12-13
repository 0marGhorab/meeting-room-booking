import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { Subject, of, throwError } from 'rxjs';
import { Booking } from '../../../core/models/booking';
import { RoomService } from '../../../core/services/room.service';
import { getCairoToday } from '../../../core/utils/office-time';
import { RoomSchedulePage } from './room-schedule-page';

const booking = (id: number, start: string, end: string, title = `Meeting ${id}`): Booking => ({
  id,
  roomId: 1,
  title,
  bookedBy: 'test.user@example.com',
  startTime: `2026-12-14T${start}:00`,
  endTime: `2026-12-14T${end}:00`,
  createdAt: '2026-12-12T09:00:00',
});

describe('RoomSchedulePage', () => {
  let getBookings: ReturnType<typeof vi.fn>;
  let getRooms: ReturnType<typeof vi.fn>;

  async function open(url: string) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'rooms/:id', component: RoomSchedulePage }], withComponentInputBinding()),
        { provide: RoomService, useValue: { getBookings, getRooms } },
      ],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url, RoomSchedulePage);
    harness.detectChanges();
    return { harness, element: harness.routeNativeElement as HTMLElement };
  }

  beforeEach(() => {
    getBookings = vi.fn().mockReturnValue(of([]));
    getRooms = vi.fn().mockReturnValue(of([{ id: 1, name: 'Nile', capacity: 8, floor: 1 }]));
  });

  it('loads the bookings of the room for the date in the URL and lists them', async () => {
    getBookings.mockReturnValue(of([booking(1, '09:00', '10:00', 'Standup'), booking(2, '10:00', '11:30')]));

    const { element } = await open('/rooms/1?date=2026-12-14');

    expect(getBookings).toHaveBeenCalledWith(1, '2026-12-14');
    expect(element.querySelector('h1')?.textContent).toContain('Nile');
    const rows = element.querySelectorAll('.booking');
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('09:00–10:00');
    expect(rows[0].textContent).toContain('Standup');
    expect(rows[0].textContent).toContain('test.user@example.com');
    expect(element.querySelector<HTMLInputElement>('input[type="date"]')?.value).toBe('2026-12-14');
  });

  it("defaults to today's date in Cairo when the URL has no date", async () => {
    await open('/rooms/1');

    expect(getBookings).toHaveBeenCalledWith(1, getCairoToday());
  });

  it('puts a new date in the URL and reloads the schedule for it', async () => {
    const { harness, element } = await open('/rooms/1?date=2026-12-14');
    const input = element.querySelector<HTMLInputElement>('input[type="date"]')!;

    input.value = '2026-12-15';
    input.dispatchEvent(new Event('change'));
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect(TestBed.inject(Router).url).toBe('/rooms/1?date=2026-12-15');
    expect(getBookings).toHaveBeenLastCalledWith(1, '2026-12-15');
  });

  it('moves to the previous and next day with the arrows, dropping prefilled times', async () => {
    const { harness, element } = await open('/rooms/1?date=2026-12-31&start=09:00&end=10:00');

    element.querySelector<HTMLButtonElement>('.next-day')!.click();
    await harness.fixture.whenStable();
    expect(TestBed.inject(Router).url).toBe('/rooms/1?date=2027-01-01');

    element.querySelector<HTMLButtonElement>('.prev-day')!.click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(TestBed.inject(Router).url).toBe('/rooms/1?date=2026-12-31');
    expect(getBookings).toHaveBeenLastCalledWith(1, '2026-12-31');
    expect(element.querySelector('#schedule-heading')?.textContent).toMatch(/Thursday,? 31 December 2026/);
  });

  it('shows the empty state when the day has no bookings', async () => {
    const { element } = await open('/rooms/1?date=2026-12-14');

    expect(element.textContent).toContain('No bookings for this day.');
  });

  it('shows "Room not found" with a link back when the API returns 404', async () => {
    getBookings.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 404, error: { detail: 'Room 99 was not found.' } })));

    const { element } = await open('/rooms/99?date=2026-12-14');

    expect(element.textContent).toContain('Room not found');
    expect(element.querySelector('.not-found a')?.getAttribute('href')).toBe('/rooms');
  });

  it('shows other errors with a Retry that loads again', async () => {
    getBookings
      .mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 500 })))
      .mockReturnValueOnce(of([booking(1, '09:00', '10:00')]));

    const { harness, element } = await open('/rooms/1?date=2026-12-14');
    expect(element.querySelector('[role="alert"]')).not.toBeNull();

    element.querySelector<HTMLButtonElement>('.retry')!.click();
    harness.detectChanges();

    expect(getBookings).toHaveBeenCalledTimes(2);
    expect(element.querySelectorAll('.booking')).toHaveLength(1);
  });

  it("ignores a slow response for a date the user has already left", async () => {
    const firstDay = new Subject<Booking[]>();
    const secondDay = new Subject<Booking[]>();
    getBookings.mockReturnValueOnce(firstDay).mockReturnValueOnce(secondDay);

    const { harness, element } = await open('/rooms/1?date=2026-12-14');
    await harness.navigateByUrl('/rooms/1?date=2026-12-15');
    harness.detectChanges();

    secondDay.next([booking(2, '15:00', '16:00', 'Second day')]);
    firstDay.next([booking(1, '09:00', '10:00', 'Stale first day')]);
    harness.detectChanges();

    expect(element.textContent).toContain('Second day');
    expect(element.textContent).not.toContain('Stale first day');
  });

  it('passes ?start= to the booking form, which picks that slot', async () => {
    const { element } = await open('/rooms/1?date=2026-12-14&start=09:00&end=10:00');

    expect(element.querySelector('button.slot[aria-pressed="true"] .slot-time')?.textContent?.trim()).toBe('09:00');
  });

  it("passes the day's bookings to the form so taken slots show as booked", async () => {
    getBookings.mockReturnValue(of([booking(1, '09:00', '10:00', 'Standup')]));
    const { element } = await open('/rooms/1?date=2026-12-14');

    const taken = Array.from(element.querySelectorAll<HTMLButtonElement>('button.slot:disabled')).map((b) =>
      b.querySelector('.slot-time')?.textContent?.trim(),
    );
    expect(taken).toEqual(['09:00']);
  });

  it('falls back to "Room {id}" when the room name cannot be loaded', async () => {
    getRooms.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));

    const { element } = await open('/rooms/3?date=2026-12-14');

    expect(element.querySelector('h1')?.textContent).toContain('Room 3');
  });
});

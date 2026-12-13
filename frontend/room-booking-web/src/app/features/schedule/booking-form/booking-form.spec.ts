import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { BROWSER_TIME_ZONE, OFFICE_NOW } from '../../../core/config/clock.config';
import { Booking, CreateBookingRequest } from '../../../core/models/booking';
import { BookingService } from '../../../core/services/booking.service';
import { BookingForm } from './booking-form';
import { BookingMessages } from './booking-rules';

const DAY = '2026-12-14';

describe('BookingForm', () => {
  let create: ReturnType<typeof vi.fn>;
  let fixture: ComponentFixture<BookingForm>;
  let element: HTMLElement;

  function render(options: { now?: string; zone?: string; start?: string; end?: string; bookings?: Booking[] } = {}) {
    TestBed.configureTestingModule({
      imports: [BookingForm],
      providers: [
        { provide: BookingService, useValue: { create } },
        { provide: OFFICE_NOW, useValue: () => options.now ?? `${DAY}T07:00:00` },
        { provide: BROWSER_TIME_ZONE, useValue: options.zone ?? 'Africa/Cairo' },
      ],
    });
    fixture = TestBed.createComponent(BookingForm);
    fixture.componentRef.setInput('roomId', 2);
    fixture.componentRef.setInput('date', DAY);
    fixture.componentRef.setInput('initialStart', options.start);
    fixture.componentRef.setInput('initialEnd', options.end);
    fixture.componentRef.setInput('bookings', options.bookings ?? []);
    fixture.detectChanges();
    element = fixture.nativeElement as HTMLElement;
  }

  function type(id: string, value: string) {
    const input = element.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    fixture.detectChanges();
  }

  const slotButtons = () => Array.from(element.querySelectorAll<HTMLButtonElement>('button.slot'));
  const slotStarts = () => slotButtons().map((b) => b.querySelector('.slot-time')?.textContent?.trim());
  const slotButton = (start: string) => slotButtons().find((b) => b.querySelector('.slot-time')?.textContent?.trim() === start)!;
  const pickedSlot = () => element.querySelector('button.slot[aria-pressed="true"] .slot-time')?.textContent?.trim();

  function pick(start: string) {
    slotButton(start).click();
    fixture.detectChanges();
  }

  function fill(start: string, title = 'Planning', bookedBy = 'Test User', pin = '1234') {
    type('booking-title', title);
    type('booking-by', bookedBy);
    type('booking-pin', pin);
    pick(start);
  }

  const existing = (start: string, end: string): Booking => ({
    id: 1,
    roomId: 2,
    title: 'Existing',
    bookedBy: 'Someone',
    startTime: `${DAY}T${start}:00`,
    endTime: `${DAY}T${end}:00`,
    createdAt: `${DAY}T06:00:00`,
  });

  const errorsOf = (id: string) =>
    Array.from(element.querySelectorAll(`#${id}-errors li`)).map((li) => li.textContent?.trim());
  const submitButton = () => element.querySelector<HTMLButtonElement>('.submit')!;
  const submit = () => {
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  const created = (request: CreateBookingRequest): Booking => ({ id: 10, ...request, createdAt: `${DAY}T07:00:00` });

  beforeEach(() => {
    create = vi.fn((request: CreateBookingRequest) => of(created(request)));
  });

  it('labels the slots as Cairo time', () => {
    render();

    expect(element.querySelector('.slots-field legend')?.textContent).toContain('Cairo time');
  });

  it('offers only the 1-hour slots inside working hours: 08:00 to 19:00 starts', () => {
    render();

    expect(slotStarts()).toEqual(['08:00', '09:00', '10:00', '11:00', '12:00', '13:00', '14:00', '15:00', '16:00', '17:00', '18:00', '19:00']);
    expect(slotButton('19:00').textContent).toContain('to 20:00');
  });

  it('hides hours that have ended today, but offers the one under way', () => {
    render({ now: `${DAY}T10:06:00` });

    expect(slotStarts()[0]).toBe('10:00');
    expect(slotStarts()).not.toContain('09:00');
  });

  it('says so when no slot is left on the day', () => {
    render({ now: `${DAY}T20:00:00` });

    expect(slotButtons()).toEqual([]);
    expect(element.querySelector('.no-slots')?.textContent).toContain('No slots left on this day.');
  });

  it('marks slots taken by a booking as booked and does not let them be picked', () => {
    // 12:30–13:30 is an older booking off the grid: it blocks both slots it touches.
    render({ bookings: [existing('10:00', '11:00'), existing('12:30', '13:30')] });

    const booked = slotButtons().filter((b) => b.disabled).map((b) => b.querySelector('.slot-time')?.textContent?.trim());
    expect(booked).toEqual(['10:00', '12:00', '13:00']);
    expect(slotButton('10:00').textContent).toContain('Booked');
    expect(slotButton('11:00').disabled).toBe(false);
  });

  const pickedSlots = () =>
    Array.from(element.querySelectorAll('button.slot[aria-pressed="true"] .slot-time')).map((e) => e.textContent?.trim());
  const pill = () => element.querySelector('.duration-pill')?.textContent?.trim();

  it('picking a slot selects it and sets the end one hour later', () => {
    render();
    pick('14:00');

    expect(pickedSlot()).toBe('14:00');
    expect(pill()).toBe('14:00–15:00 · 1 h');
  });

  it('picks several hours in a row: neighbouring slots extend the selection on either side', () => {
    render();
    pick('11:00');
    pick('12:00');
    pick('10:00');

    expect(pickedSlots()).toEqual(['10:00', '11:00', '12:00']);
    expect(pill()).toBe('10:00–13:00 · 3 h');
  });

  it('stops at 4 hours and says so', () => {
    render();
    ['09:00', '10:00', '11:00', '12:00', '13:00'].forEach(pick);

    expect(pickedSlots()).toEqual(['09:00', '10:00', '11:00', '12:00']);
    expect(element.querySelector('.hint')?.textContent).toContain('Up to 4 hours per booking.');
  });

  it('shrinks from either end, clears the last one, and starts over on a slot that is not next to it', () => {
    render();
    ['09:00', '10:00', '11:00'].forEach(pick);

    pick('11:00');
    expect(pickedSlots()).toEqual(['09:00', '10:00']);
    pick('09:00');
    expect(pickedSlots()).toEqual(['10:00']);
    pick('15:00');
    expect(pickedSlots()).toEqual(['15:00']);
    pick('15:00');
    expect(pickedSlots()).toEqual([]);
  });

  it('cannot stretch a selection across a booked slot', () => {
    render({ bookings: [existing('11:00', '12:00')] });
    pick('10:00');
    pick('12:00');

    // 12:00 is not next to 10:00 (11:00 is booked), so it starts a new selection.
    expect(pickedSlots()).toEqual(['12:00']);
  });

  it('sends a multi-hour selection as one booking', () => {
    render();
    type('booking-title', 'Workshop');
    type('booking-by', 'Test User');
    type('booking-pin', '1234');
    ['14:00', '15:00'].forEach(pick);
    submit();

    expect(create).toHaveBeenCalledWith(
      expect.objectContaining({ startTime: '2026-12-14T14:00:00', endTime: '2026-12-14T16:00:00' }),
    );
  });

  it('prefills the slots passed in, e.g. from a room suggestion', () => {
    render({ start: '09:00', end: '11:00' });

    expect(pickedSlots()).toEqual(['09:00', '10:00']);
    expect(pill()).toBe('09:00–11:00 · 2 h');
  });

  it('ignores malformed prefilled times', () => {
    render({ start: '9am', end: '<b>' });

    expect(pickedSlot()).toBeUndefined();
  });

  it('explains a prefilled time that is not a valid slot', () => {
    render({ now: `${DAY}T10:30:00`, start: '09:30', end: '10:30' });
    submit();

    expect(errorsOf('booking-slot')).toEqual([BookingMessages.inPast, BookingMessages.startNotOnSlot]);
    expect(submitButton().disabled).toBe(true);
  });

  it('shows required messages and keeps the button disabled for an empty form', () => {
    render();
    type('booking-title', '   ');
    type('booking-title', '');
    submit();

    expect(errorsOf('booking-title')).toEqual([BookingMessages.titleRequired]);
    expect(errorsOf('booking-slot')).toEqual([BookingMessages.slotRequired]);
    expect(submitButton().disabled).toBe(true);
  });

  it('asks for a 4-digit PIN', () => {
    render();
    type('booking-pin', '12');

    expect(errorsOf('booking-pin')).toEqual([BookingMessages.pinFormat]);
    expect(element.querySelector('label[for="booking-pin"]')?.textContent).toContain('you need it to cancel');

    type('booking-pin', '');
    expect(errorsOf('booking-pin')).toEqual([BookingMessages.pinRequired]);
  });

  it('keeps only digits in the PIN, at most 4', () => {
    render();
    type('booking-pin', '1a2b3c4d5');

    expect(element.querySelector<HTMLInputElement>('#booking-pin')!.value).toBe('1234');
    expect(errorsOf('booking-pin')).toEqual([]);
    expect(element.querySelector<HTMLInputElement>('#booking-pin')!.type).toBe('password');
  });

  it('sends Cairo times as plain strings, without Z or an offset', () => {
    render();
    fill('09:00', 'Retro', 'Test User');
    submit();

    expect(create).toHaveBeenCalledWith({
      roomId: 2,
      title: 'Retro',
      bookedBy: 'Test User',
      startTime: '2026-12-14T09:00:00',
      endTime: '2026-12-14T10:00:00',
      pin: '1234',
    });
    const body = create.mock.calls[0][0] as CreateBookingRequest;
    expect(body.startTime).not.toContain('Z');
    expect(body.endTime).not.toContain('Z');
  });

  it('disables the button while the request is in flight', () => {
    const response = new Subject<Booking>();
    create.mockReturnValue(response);
    render();
    fill('09:00');
    submit();

    expect(submitButton().disabled).toBe(true);
    expect(submitButton().textContent).toContain('Booking…');

    submit();
    expect(create).toHaveBeenCalledOnce();
  });

  it('on success resets the form, shows a message and emits created', () => {
    render();
    const onCreated = vi.fn();
    fixture.componentInstance.created.subscribe(onCreated);
    fill('09:00', 'Standup');
    submit();

    expect(onCreated).toHaveBeenCalledWith(expect.objectContaining({ id: 10, title: 'Standup' }));
    expect(element.querySelector('.banner-success')?.textContent).toContain('Booked "Standup", 09:00–10:00. Keep your PIN');
    expect(element.querySelector<HTMLInputElement>('#booking-pin')!.value).toBe('');
    expect(element.querySelector<HTMLInputElement>('#booking-title')!.value).toBe('');
    expect(errorsOf('booking-title')).toEqual([]);
  });

  it('puts API 400 field errors on the matching controls', () => {
    create.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: { errors: { StartTime: ['Booking start time cannot be in the past.'], title: ['Title is too odd.'] } },
          }),
      ),
    );
    render();
    fill('09:00');
    submit();

    expect(errorsOf('booking-slot')).toEqual(['Booking start time cannot be in the past.']);
    expect(errorsOf('booking-title')).toEqual(['Title is too odd.']);
    expect(element.querySelector('.banner-error')?.textContent).toContain('Please correct the highlighted fields.');

    // Editing the field clears the server's message for it.
    type('booking-title', 'Better title');
    expect(errorsOf('booking-title')).toEqual([]);
  });

  it('on 409 shows the banner, keeps the values and asks for a refresh', () => {
    create.mockReturnValue(
      throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'This room is already booked for the selected time.' } })),
    );
    render();
    const onRefresh = vi.fn();
    const onCreated = vi.fn();
    fixture.componentInstance.refreshNeeded.subscribe(onRefresh);
    fixture.componentInstance.created.subscribe(onCreated);
    fill('09:00', 'Planning');
    submit();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('This room is already booked for the selected time.');
    expect(element.querySelector<HTMLInputElement>('#booking-title')!.value).toBe('Planning');
    expect(pickedSlot()).toBe('09:00');
    expect(onRefresh).toHaveBeenCalledOnce();
    expect(onCreated).not.toHaveBeenCalled();
    expect(submitButton().disabled).toBe(false);
  });

  it('shows a friendly message when the server cannot be reached', () => {
    create.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    render();
    fill('09:00');
    submit();

    expect(element.querySelector('.banner-error')?.textContent).toContain('Cannot reach the server');
  });

  describe('zone warning', () => {
    it('is hidden when the browser is on Cairo time', () => {
      render({ zone: 'Africa/Cairo' });

      expect(element.querySelector('.zone-warning')).toBeNull();
    });

    it('is hidden for another zone that has the same offset right now', () => {
      vi.useFakeTimers({ toFake: ['Date'] });
      vi.setSystemTime(new Date('2026-12-14T09:00:00Z'));
      try {
        render({ zone: 'Europe/Athens' });
        expect(element.querySelector('.zone-warning')).toBeNull();
      } finally {
        vi.useRealTimers();
      }
    });

    it('shows the exact difference when the offsets differ', () => {
      vi.useFakeTimers({ toFake: ['Date'] });
      vi.setSystemTime(new Date('2026-12-14T09:00:00Z'));
      try {
        render({ zone: 'Europe/Berlin' });
        expect(element.querySelector('.zone-warning')?.textContent).toContain(
          'Your time zone is 1 hour behind office time. All booking times are in Cairo time.',
        );
      } finally {
        vi.useRealTimers();
      }
    });
  });
});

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

  function render(options: { now?: string; zone?: string; start?: string; end?: string } = {}) {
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

  function fill(start: string, end: string, title = 'Planning', bookedBy = 'Test User') {
    type('booking-title', title);
    type('booking-by', bookedBy);
    type('booking-start', start);
    type('booking-end', end);
  }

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

  it('labels the times as Cairo time', () => {
    render();

    expect(element.querySelector('label[for="booking-start"]')?.textContent).toContain('Cairo time');
    expect(element.querySelector('label[for="booking-end"]')?.textContent).toContain('Cairo time');
  });

  it('prefills the times passed in, e.g. from a room suggestion', () => {
    render({ start: '09:00', end: '10:30' });

    expect(element.querySelector<HTMLInputElement>('#booking-start')!.value).toBe('09:00');
    expect(element.querySelector<HTMLInputElement>('#booking-end')!.value).toBe('10:30');
  });

  it('ignores malformed prefilled times', () => {
    render({ start: '9am', end: '<b>' });

    expect(element.querySelector<HTMLInputElement>('#booking-start')!.value).toBe('');
  });

  it('shows required messages and keeps the button disabled for an empty form', () => {
    render();
    type('booking-title', '   ');
    type('booking-title', '');

    expect(errorsOf('booking-title')).toEqual([BookingMessages.titleRequired]);
    expect(submitButton().disabled).toBe(true);
  });

  it('rejects an end time that is not after the start time', () => {
    render();
    fill('10:00', '10:00');

    expect(errorsOf('booking-end')).toEqual([BookingMessages.endNotAfterStart]);
    expect(submitButton().disabled).toBe(true);
  });

  it('rejects a booking over 4 hours but accepts exactly 4 hours', () => {
    render();
    fill('09:00', '13:30');
    expect(errorsOf('booking-end')).toEqual([BookingMessages.tooLong]);

    type('booking-end', '13:00');
    expect(errorsOf('booking-end')).toEqual([]);
    expect(submitButton().disabled).toBe(false);
  });

  it('rejects times outside 08:00 to 20:00', () => {
    render();
    fill('07:30', '20:30');

    expect(errorsOf('booking-start')).toEqual([BookingMessages.outsideHours]);
    expect(errorsOf('booking-end')).toContain(BookingMessages.outsideHours);
  });

  it('rejects a start in the past using the current Cairo time', () => {
    render({ now: `${DAY}T11:15:00` });
    fill('11:00', '12:00');

    expect(errorsOf('booking-start')).toEqual([BookingMessages.inPast]);
  });

  it('shows all errors of a field together, not only the first', () => {
    render({ now: `${DAY}T07:30:00` });
    fill('07:00', '21:00');

    expect(errorsOf('booking-start')).toEqual([BookingMessages.inPast, BookingMessages.outsideHours]);
    expect(errorsOf('booking-end')).toEqual([BookingMessages.outsideHours, BookingMessages.tooLong]);
  });

  it('sends Cairo times as plain strings, without Z or an offset', () => {
    render();
    fill('09:30', '10:30', 'Retro', 'Test User');
    submit();

    expect(create).toHaveBeenCalledWith({
      roomId: 2,
      title: 'Retro',
      bookedBy: 'Test User',
      startTime: '2026-12-14T09:30:00',
      endTime: '2026-12-14T10:30:00',
    });
    const body = create.mock.calls[0][0] as CreateBookingRequest;
    expect(body.startTime).not.toContain('Z');
    expect(body.endTime).not.toContain('Z');
  });

  it('disables the button while the request is in flight', () => {
    const response = new Subject<Booking>();
    create.mockReturnValue(response);
    render();
    fill('09:00', '10:00');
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
    fill('09:00', '10:00', 'Standup');
    submit();

    expect(onCreated).toHaveBeenCalledWith(expect.objectContaining({ id: 10, title: 'Standup' }));
    expect(element.querySelector('.banner-success')?.textContent).toContain('Booked "Standup", 09:00–10:00.');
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
    fill('09:00', '10:00');
    submit();

    expect(errorsOf('booking-start')).toEqual(['Booking start time cannot be in the past.']);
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
    fill('09:00', '10:00', 'Planning');
    submit();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('This room is already booked for the selected time.');
    expect(element.querySelector<HTMLInputElement>('#booking-title')!.value).toBe('Planning');
    expect(element.querySelector<HTMLInputElement>('#booking-start')!.value).toBe('09:00');
    expect(onRefresh).toHaveBeenCalledOnce();
    expect(onCreated).not.toHaveBeenCalled();
    expect(submitButton().disabled).toBe(false);
  });

  it('shows a friendly message when the server cannot be reached', () => {
    create.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    render();
    fill('09:00', '10:00');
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

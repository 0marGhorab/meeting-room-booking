import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { Booking } from '../../../core/models/booking';
import { LoadState } from '../../../core/models/load-state';
import { BookingService } from '../../../core/services/booking.service';
import { BookingList } from './booking-list';

const booking = (id: number, title: string): Booking => ({
  id,
  roomId: 1,
  title,
  bookedBy: 'Test User',
  startTime: '2026-12-14T09:00:00',
  endTime: '2026-12-14T10:00:00',
  createdAt: '2026-12-12T09:00:00',
});

describe('BookingList', () => {
  let cancel: ReturnType<typeof vi.fn>;
  let fixture: ComponentFixture<BookingList>;
  let element: HTMLElement;
  let changed: ReturnType<typeof vi.fn<() => void>>;

  function render(state: LoadState<Booking[]>) {
    TestBed.configureTestingModule({
      imports: [BookingList],
      providers: [provideRouter([]), { provide: BookingService, useValue: { cancel } }],
    });
    fixture = TestBed.createComponent(BookingList);
    fixture.componentRef.setInput('state', state);
    changed = vi.fn<() => void>();
    fixture.componentInstance.changed.subscribe(changed);
    fixture.detectChanges();
    element = fixture.nativeElement as HTMLElement;
  }

  const click = (selector: string) => {
    element.querySelector<HTMLButtonElement>(selector)!.click();
    fixture.detectChanges();
  };

  const typePin = (pin: string) => {
    const input = element.querySelector<HTMLInputElement>('.confirm .pin-input')!;
    input.value = pin;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  };
  const confirmWithPin = (pin = '1234') => {
    click('.cancel');
    typePin(pin);
    click('.confirm-yes');
  };
  const pinError = () => element.querySelector('.pin-error')?.textContent?.trim();

  beforeEach(() => {
    cancel = vi.fn().mockReturnValue(of(undefined));
  });

  it('shows a loading message', () => {
    render({ status: 'loading' });
    expect(element.textContent).toContain('Loading bookings');
  });

  it('emits retry from the error panel', () => {
    render({ status: 'error', error: { status: 500, message: 'Server trouble' } });
    const retry = vi.fn<() => void>();
    fixture.componentInstance.retry.subscribe(retry);

    expect(element.textContent).toContain('Server trouble');
    click('.retry');

    expect(retry).toHaveBeenCalledOnce();
  });

  it('draws each booking on the 08:00–20:00 day bar and shows free time and initials', () => {
    render({ status: 'loaded', data: [booking(1, 'Standup')] });

    const segment = element.querySelector<HTMLElement>('.day-bar-segment')!;
    expect(segment.style.left).toBe('8.333333333333332%');
    expect(element.querySelector('.free')?.textContent).toContain('11 h free');
    expect(element.querySelector('.duration')?.textContent).toContain('1 h');
    expect(element.querySelector('.avatar')?.textContent).toBe('TU');
  });

  describe('cancel', () => {
    beforeEach(() => render({ status: 'loaded', data: [booking(1, 'Standup'), booking(2, 'Retro')] }));

    it('asks for confirmation and sends nothing until confirmed', () => {
      click('.cancel');

      expect(element.querySelector('.confirm label')?.textContent).toContain('PIN to cancel');
      expect(cancel).not.toHaveBeenCalled();
    });

    it('does nothing when the user answers No', () => {
      click('.cancel');
      click('.confirm-no');

      expect(element.querySelector('.confirm')).toBeNull();
      expect(cancel).not.toHaveBeenCalled();
      expect(changed).not.toHaveBeenCalled();
    });

    it('cancels the confirmed booking and asks the page to reload', () => {
      confirmWithPin();

      expect(cancel).toHaveBeenCalledWith(1, '1234');
      expect(changed).toHaveBeenCalledOnce();
    });

    it('keeps "Yes, cancel" disabled until 4 digits are typed, and keeps only digits', () => {
      click('.cancel');
      const yes = () => element.querySelector<HTMLButtonElement>('.confirm-yes')!;
      expect(yes().disabled).toBe(true);

      typePin('12a');
      expect(element.querySelector<HTMLInputElement>('.confirm .pin-input')!.value).toBe('12');
      expect(yes().disabled).toBe(true);

      typePin('12345');
      expect(element.querySelector<HTMLInputElement>('.confirm .pin-input')!.value).toBe('1234');
      expect(yes().disabled).toBe(false);
    });

    it('on a wrong PIN (403) keeps the panel open, says so and clears the PIN', () => {
      cancel.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 403, error: { detail: 'The PIN is incorrect.' } })));
      confirmWithPin('9999');

      expect(element.querySelector('.confirm')).not.toBeNull();
      expect(pinError()).toBe('The PIN is incorrect.');
      expect(element.querySelector<HTMLInputElement>('.confirm .pin-input')!.value).toBe('');
      expect(changed).not.toHaveBeenCalled();

      // Typing again clears the message.
      typePin('1');
      expect(pinError()).toBe('');
    });

    it('shows the lockout message after too many wrong PINs (429)', () => {
      cancel.mockReturnValue(
        throwError(() => new HttpErrorResponse({ status: 429, error: { detail: 'Too many wrong PINs. Try again in 15 minutes.' } })),
      );
      confirmWithPin();

      expect(pinError()).toBe('Too many wrong PINs. Try again in 15 minutes.');
    });

    it("shows the API's PIN message from a 400", () => {
      cancel.mockReturnValue(
        throwError(() => new HttpErrorResponse({ status: 400, error: { errors: { pin: ['PIN must be exactly 4 digits.'] } } })),
      );
      confirmWithPin();

      expect(pinError()).toBe('PIN must be exactly 4 digits.');
    });

    it('disables the buttons while the cancel is running', () => {
      const response = new Subject<void>();
      cancel.mockReturnValue(response);
      confirmWithPin();

      expect(element.querySelector<HTMLButtonElement>('.confirm-yes')!.disabled).toBe(true);
      expect(element.querySelector<HTMLButtonElement>('.confirm-yes')!.textContent).toContain('Cancelling…');
      expect(element.querySelector<HTMLButtonElement>('.confirm-no')!.disabled).toBe(true);

      response.next();
      response.complete();
      fixture.detectChanges();
      expect(element.querySelector('.confirm')).toBeNull();
    });

    it('shows the error when cancelling fails', () => {
      cancel.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
      confirmWithPin();

      expect(element.querySelector('[role="alert"]')?.textContent).toContain('Could not cancel the booking: Cannot reach the server');
      expect(changed).not.toHaveBeenCalled();
    });

    it('reloads when the booking was already removed (404)', () => {
      cancel.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 404, error: { detail: 'Booking 1 was not found.' } })));
      confirmWithPin();

      expect(element.querySelector('[role="alert"]')?.textContent).toContain('Booking 1 was not found.');
      expect(changed).toHaveBeenCalledOnce();
    });
  });
});

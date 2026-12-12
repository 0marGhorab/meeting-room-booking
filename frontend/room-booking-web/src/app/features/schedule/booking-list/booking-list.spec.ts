import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LoadState } from '../../../core/models/load-state';
import { Booking } from '../../../core/models/booking';
import { BookingList } from './booking-list';

describe('BookingList', () => {
  function render(state: LoadState<Booking[]>) {
    TestBed.configureTestingModule({ imports: [BookingList], providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(BookingList);
    fixture.componentRef.setInput('state', state);
    fixture.detectChanges();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('shows a loading message', () => {
    expect(render({ status: 'loading' }).element.textContent).toContain('Loading bookings');
  });

  it('emits retry from the error panel', () => {
    const { fixture, element } = render({ status: 'error', error: { status: 500, message: 'Server trouble' } });
    const retry = vi.fn();
    fixture.componentInstance.retry.subscribe(retry);

    expect(element.textContent).toContain('Server trouble');
    element.querySelector<HTMLButtonElement>('.retry')!.click();

    expect(retry).toHaveBeenCalledOnce();
  });
});

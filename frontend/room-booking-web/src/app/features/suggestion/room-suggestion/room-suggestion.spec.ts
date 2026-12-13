import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { OFFICE_NOW } from '../../../core/config/clock.config';
import { Room } from '../../../core/models/room';
import { RoomService } from '../../../core/services/room.service';
import { RoomSuggestion } from './room-suggestion';

const aswan: Room = { id: 4, name: 'Aswan', capacity: 6, floor: 2 };
const nile: Room = { id: 1, name: 'Nile', capacity: 8, floor: 1 };

describe('RoomSuggestion', () => {
  let findAvailable: ReturnType<typeof vi.fn>;
  let now: string;
  let fixture: ComponentFixture<RoomSuggestion>;
  let element: HTMLElement;

  function render() {
    TestBed.configureTestingModule({
      imports: [RoomSuggestion],
      providers: [
        provideRouter([]),
        { provide: RoomService, useValue: { findAvailable } },
        { provide: OFFICE_NOW, useValue: () => now },
      ],
    });
    fixture = TestBed.createComponent(RoomSuggestion);
    fixture.detectChanges();
    element = fixture.nativeElement as HTMLElement;
  }

  const fab = () => element.querySelector<HTMLButtonElement>('.fab')!;
  const openPanel = () => {
    fab().click();
    fixture.detectChanges();
  };
  function type(id: string, value: string) {
    const input = element.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }
  const slotOptions = () =>
    Array.from(element.querySelectorAll<HTMLOptionElement>('#suggest-slot option')).filter((o) => o.value).map((o) => o.textContent?.trim());
  function chooseSlot(start: string) {
    const select = element.querySelector<HTMLSelectElement>('#suggest-slot')!;
    select.value = start;
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  }
  const hourOptions = () =>
    Array.from(element.querySelectorAll<HTMLOptionElement>('#suggest-hours option')).map((o) => o.textContent?.trim());
  function chooseHours(label: string) {
    const select = element.querySelector<HTMLSelectElement>('#suggest-hours')!;
    select.selectedIndex = Array.from(select.options).findIndex((o) => o.textContent?.trim() === label);
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  }
  function search(start = '09:00', people = '5', hours = '') {
    if (start) chooseSlot(start);
    if (hours) chooseHours(hours);
    type('suggest-attendees', people);
    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  }

  beforeEach(() => {
    now = '2026-12-14T07:00:00';
    findAvailable = vi.fn().mockReturnValue(of([aswan, nile]));
  });

  it('is a closed floating button until clicked', () => {
    render();

    expect(fab().getAttribute('aria-label')).toBe('Find a room');
    expect(fab().getAttribute('aria-expanded')).toBe('false');
    expect(element.querySelector('.panel')).toBeNull();

    openPanel();
    expect(element.querySelector('.panel')).not.toBeNull();
    expect(fab().getAttribute('aria-expanded')).toBe('true');
  });

  it('closes with the close button and with Escape', () => {
    render();
    openPanel();
    element.querySelector<HTMLButtonElement>('.close')!.click();
    fixture.detectChanges();
    expect(element.querySelector('.panel')).toBeNull();

    openPanel();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(element.querySelector('.panel')).toBeNull();
  });

  it("defaults the day to today in Cairo and asks the API with the user's slot and group size", () => {
    render();
    openPanel();
    expect(element.querySelector<HTMLInputElement>('#suggest-date')!.value).toBe('2026-12-14');

    search('09:00', '5');

    expect(findAvailable).toHaveBeenCalledWith('2026-12-14', '09:00', '10:00', 5);
  });

  it('suggests the first (best fit) room and lists the others', () => {
    render();
    openPanel();
    search();

    expect(element.querySelector('.best .room-name')?.textContent).toBe('Aswan');
    expect(element.querySelector('.best')?.textContent).toContain('6 people · Floor 2');
    expect(element.querySelector('.alternatives')?.textContent).toContain('Nile');
  });

  it('links "Book it" to the room with the same day and times prefilled', () => {
    render();
    openPanel();
    search('15:00');

    const link = element.querySelector<HTMLAnchorElement>('.book')!;
    expect(link.textContent).toContain('Book it for 15:00–16:00');
    expect(link.getAttribute('href')).toBe('/rooms/4?date=2026-12-14&start=15:00&end=16:00');
  });

  it('says so when no room fits', () => {
    findAvailable.mockReturnValue(of([]));
    render();
    openPanel();
    search('09:00', '50');

    expect(element.querySelector('.empty')?.textContent).toContain('No room is free for 50 people at that time.');
  });

  it('offers only the 1-hour slots inside working hours: 08:00 to 19:00 starts', () => {
    render();
    openPanel();

    expect(slotOptions()).toHaveLength(12);
    expect(slotOptions()[0]).toBe('08:00');
    expect(slotOptions()[11]).toBe('19:00');
  });

  it('searches for several hours in a row, never past closing time', () => {
    render();
    openPanel();
    expect(hourOptions()).toEqual(['1 hour', '2 hours', '3 hours', '4 hours']);

    search('10:00', '5', '3 hours');
    expect(findAvailable).toHaveBeenCalledWith('2026-12-14', '10:00', '13:00', 5);
    expect(element.querySelector('.slot-summary')?.textContent).toContain('10:00 – 13:00');

    // From 18:00 only 2 hours fit; the chosen 3 hours shrink to 2.
    chooseSlot('18:00');
    expect(hourOptions()).toEqual(['1 hour', '2 hours']);
    expect(element.querySelector('.slot-summary')?.textContent).toContain('18:00 – 20:00');
  });

  it('leaves out hours that have ended, but offers the one under way', () => {
    now = '2026-12-14T16:20:00';
    render();
    openPanel();
    expect(slotOptions()).toEqual(['16:00', '17:00', '18:00', '19:00']);

    type('suggest-date', '2026-12-15');
    expect(slotOptions()).toHaveLength(12);

    type('suggest-date', '2026-12-13');
    expect(slotOptions()).toEqual([]);
    expect(element.querySelector('#suggest-slot option')?.textContent).toContain('No slots left on this day');
  });

  it('asks for a slot before asking the API', () => {
    render();
    openPanel();
    search('');

    expect(element.querySelector('.problems')?.textContent).toContain('Pick a time slot.');
    expect(element.querySelector<HTMLButtonElement>('.search')!.disabled).toBe(true);
    expect(findAvailable).not.toHaveBeenCalled();
  });

  it('rejects a group size below 1', () => {
    render();
    openPanel();
    search('09:00', '0');

    expect(element.querySelector('.problems')?.textContent).toContain('Number of people must be between 1 and 1000.');
    expect(findAvailable).not.toHaveBeenCalled();
  });

  it("shows the API's rule messages from a 400", () => {
    findAvailable.mockReturnValue(
      throwError(
        () => new HttpErrorResponse({ status: 400, error: { errors: { startTime: ['Booking start time cannot be in the past.'] } } }),
      ),
    );
    render();
    openPanel();
    search();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Booking start time cannot be in the past.');
  });

  it('disables the button while searching', () => {
    findAvailable.mockReturnValue(new Subject<Room[]>());
    render();
    openPanel();
    search();

    expect(element.querySelector<HTMLButtonElement>('.search')!.disabled).toBe(true);
    expect(element.querySelector('.search')?.textContent).toContain('Searching…');
  });
});

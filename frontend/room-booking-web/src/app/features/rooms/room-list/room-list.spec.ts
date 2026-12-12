import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { Room } from '../../../core/models/room';
import { RoomService } from '../../../core/services/room.service';
import { NETWORK_ERROR_MESSAGE } from '../../../core/utils/api-error';
import { RoomList } from './room-list';

const rooms: Room[] = [
  { id: 1, name: 'Nile', capacity: 8, floor: 1 },
  { id: 5, name: 'Alexandria Boardroom', capacity: 20, floor: 3 },
];

describe('RoomList', () => {
  let getRooms: ReturnType<typeof vi.fn>;

  async function render() {
    TestBed.configureTestingModule({
      imports: [RoomList],
      providers: [provideRouter([]), { provide: RoomService, useValue: { getRooms } }],
    });
    const fixture = TestBed.createComponent(RoomList);
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  beforeEach(() => {
    getRooms = vi.fn();
  });

  it('shows each room with its name, capacity and floor, linking to its schedule', async () => {
    getRooms.mockReturnValue(of(rooms));

    const { element } = await render();

    const cards = element.querySelectorAll<HTMLAnchorElement>('.room-card');
    expect(cards).toHaveLength(2);
    expect(cards[0].textContent).toContain('Nile');
    expect(cards[0].textContent).toContain('8 people');
    expect(cards[0].textContent).toContain('Floor 1');
    expect(cards[1].getAttribute('href')).toBe('/rooms/5');
  });

  it('shows a loading message until the rooms arrive', async () => {
    const response = new Subject<Room[]>();
    getRooms.mockReturnValue(response);

    const { fixture, element } = await render();
    expect(element.textContent).toContain('Loading rooms');

    response.next(rooms);
    response.complete();
    await fixture.whenStable();

    expect(element.textContent).not.toContain('Loading rooms');
    expect(element.querySelectorAll('.room-card')).toHaveLength(2);
  });

  it('shows an empty message when there are no rooms', async () => {
    getRooms.mockReturnValue(of([]));

    const { element } = await render();

    expect(element.textContent).toContain('No rooms are available.');
  });

  it('shows the error and reloads when Retry is clicked', async () => {
    getRooms.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 }))).mockReturnValueOnce(of(rooms));

    const { fixture, element } = await render();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain(NETWORK_ERROR_MESSAGE);

    element.querySelector<HTMLButtonElement>('.retry')!.click();
    await fixture.whenStable();

    expect(getRooms).toHaveBeenCalledTimes(2);
    expect(element.querySelector('[role="alert"]')).toBeNull();
    expect(element.querySelectorAll('.room-card')).toHaveLength(2);
  });
});

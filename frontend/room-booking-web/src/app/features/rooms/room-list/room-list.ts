import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { LoadState } from '../../../core/models/load-state';
import { Room } from '../../../core/models/room';
import { RoomService } from '../../../core/services/room.service';
import { toApiError } from '../../../core/utils/api-error';
import { ErrorPanel } from '../../../shared/error-panel/error-panel';
import { roomTone } from '../../../shared/room-tone';

@Component({
  selector: 'app-room-list',
  imports: [RouterLink, ErrorPanel],
  templateUrl: './room-list.html',
  styleUrl: './room-list.css',
})
export class RoomList {
  private readonly roomService = inject(RoomService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly state = signal<LoadState<Room[]>>({ status: 'loading' });
  protected readonly tone = roomTone;
  protected readonly placeholders = [1, 2, 3];

  constructor() {
    this.load();
  }

  protected load(): void {
    this.state.set({ status: 'loading' });
    this.roomService
      .getRooms()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (rooms) => this.state.set({ status: 'loaded', data: rooms }),
        error: (error: unknown) => this.state.set({ status: 'error', error: toApiError(error) }),
      });
  }
}

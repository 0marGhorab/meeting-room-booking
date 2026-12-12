import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'rooms' },
  {
    path: 'rooms',
    title: 'Rooms',
    loadComponent: () => import('./features/rooms/room-list/room-list').then((m) => m.RoomList),
  },
  {
    path: 'rooms/:id',
    title: 'Room schedule',
    loadComponent: () =>
      import('./features/schedule/room-schedule-page/room-schedule-page').then((m) => m.RoomSchedulePage),
  },
  { path: '**', redirectTo: 'rooms' },
];

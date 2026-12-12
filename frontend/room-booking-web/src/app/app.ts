import { Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { RoomSuggestion } from './features/suggestion/room-suggestion/room-suggestion';
import { OfficeClock } from './shared/office-clock/office-clock';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, OfficeClock, RoomSuggestion],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {}

import { Component } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { OfficeClock } from './shared/office-clock/office-clock';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, OfficeClock],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {}

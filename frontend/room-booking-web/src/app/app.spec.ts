import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([])],
    }).compileComponents();
  });

  it('renders the header with the app title', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();

    const title = (fixture.nativeElement as HTMLElement).querySelector('.app-title');
    expect(title?.textContent).toContain('Meeting Room Booking');
  });
});

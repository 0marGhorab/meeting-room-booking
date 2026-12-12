import { TestBed } from '@angular/core/testing';
import { OfficeClock } from './office-clock';

describe('OfficeClock', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    // 08:05:09 UTC in winter is 10:05:09 in Cairo (UTC+2), whatever zone runs the test.
    vi.setSystemTime(new Date('2026-12-14T08:05:09Z'));
  });

  afterEach(() => vi.useRealTimers());

  function render() {
    const fixture = TestBed.createComponent(OfficeClock);
    fixture.detectChanges();
    return { fixture, text: () => (fixture.nativeElement as HTMLElement).textContent ?? '' };
  }

  it('shows the date and time in Cairo', () => {
    const { text } = render();

    expect(text()).toContain('Cairo time');
    expect(text()).toContain('14 Dec 2026');
    expect(text()).toContain('10:05:09');
  });

  it('ticks every second', () => {
    const { fixture, text } = render();

    vi.advanceTimersByTime(1000);
    fixture.detectChanges();

    expect(text()).toContain('10:05:10');
  });

  it('clears its timer when destroyed', () => {
    const clearInterval = vi.spyOn(globalThis, 'clearInterval');
    const { fixture } = render();

    fixture.destroy();

    expect(clearInterval).toHaveBeenCalledOnce();
    expect(vi.getTimerCount()).toBe(0);
  });
});

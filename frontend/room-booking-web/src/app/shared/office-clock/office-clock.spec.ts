import { TestBed } from '@angular/core/testing';
import { OfficeClock } from './office-clock';

describe('OfficeClock', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    // 08:05:09 UTC on Monday 14 Dec 2026 is 10:05:09 in Cairo (UTC+2), whatever zone runs the test.
    vi.setSystemTime(new Date('2026-12-14T08:05:09Z'));
  });

  afterEach(() => vi.useRealTimers());

  function render() {
    const fixture = TestBed.createComponent(OfficeClock);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    return {
      fixture,
      text: () => element.textContent ?? '',
      hand: (name: string) => element.querySelector(`.hand.${name}`)?.getAttribute('transform'),
    };
  }

  it('shows the date and time in Cairo with its UTC offset', () => {
    const { text } = render();

    expect(text()).toContain('Cairo time');
    expect(text()).toContain('GMT+2');
    expect(text()).toContain('10:05:09');
    expect(text()).toContain('Mon 14 Dec');
  });

  it('points the analog hands at the Cairo time', () => {
    const { hand } = render();

    expect(hand('hour')).toBe('rotate(302.575 50 50)');
    expect(hand('minute')).toBe('rotate(30.9 50 50)');
    expect(hand('second')).toBe('rotate(54 50 50)');
  });

  it('ticks every second', () => {
    const { fixture, text, hand } = render();

    vi.advanceTimersByTime(1000);
    fixture.detectChanges();

    expect(text()).toContain('10:05:10');
    expect(hand('second')).toBe('rotate(60 50 50)');
  });

  it('clears its timer when destroyed', () => {
    const clearInterval = vi.spyOn(globalThis, 'clearInterval');
    const { fixture } = render();

    fixture.destroy();

    expect(clearInterval).toHaveBeenCalledOnce();
    expect(vi.getTimerCount()).toBe(0);
  });
});

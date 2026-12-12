import {
  addDays,
  formatDay,
  formatDuration,
  minutesOfDay,
  buildDateTime,
  describeZoneDifference,
  getCairoNow,
  getCairoToday,
  getZoneOffsetDifference,
  timeOfDay,
  utcOffsetMinutes,
} from './office-time';

describe('buildDateTime', () => {
  it('builds the API format from a date and a time', () => {
    expect(buildDateTime('2026-12-14', '09:30')).toBe('2026-12-14T09:30:00');
  });

  it('never adds a Z or an offset, so the time is not shifted to UTC', () => {
    const value = buildDateTime('2026-07-01', '19:00');

    expect(value).not.toContain('Z');
    expect(value).not.toMatch(/[+-]\d{2}:\d{2}$/);
    expect(value).toBe('2026-07-01T19:00:00');
  });

  it.each([
    ['2026-12-14', '9:30'],
    ['14/12/2026', '09:30'],
    ['2026-12-14', '24:00'],
    ['', ''],
  ])('rejects malformed input %s %s', (date, time) => {
    expect(() => buildDateTime(date, time)).toThrow();
  });
});

describe('timeOfDay', () => {
  it('takes HH:mm from an API date-time', () => {
    expect(timeOfDay('2026-12-14T08:00:00')).toBe('08:00');
  });
});

describe('Cairo time', () => {
  it('converts an instant to Cairo wall-clock time in winter (UTC+2)', () => {
    expect(getCairoNow(new Date('2026-12-14T08:05:09Z'))).toBe('2026-12-14T10:05:09');
  });

  it('converts an instant to Cairo wall-clock time in summer (UTC+3)', () => {
    expect(getCairoNow(new Date('2026-07-01T08:00:00Z'))).toBe('2026-07-01T11:00:00');
  });

  it("uses Cairo's date, which can already be tomorrow in UTC terms", () => {
    expect(getCairoToday(new Date('2026-12-14T22:30:00Z'))).toBe('2026-12-15');
  });

  it('knows the UTC offsets of zones at a given instant', () => {
    const winter = new Date('2026-12-14T12:00:00Z');

    expect(utcOffsetMinutes('Africa/Cairo', winter)).toBe(120);
    expect(utcOffsetMinutes('Europe/London', winter)).toBe(0);
    expect(utcOffsetMinutes('Asia/Kolkata', winter)).toBe(330);
  });
});

describe('getZoneOffsetDifference', () => {
  const winter = new Date('2026-12-14T12:00:00Z');

  it('is 0 for Cairo itself', () => {
    expect(getZoneOffsetDifference(winter, 'Africa/Cairo')).toBe(0);
  });

  it('is 0 for a different zone with the same offset at that moment', () => {
    expect(getZoneOffsetDifference(winter, 'Europe/Athens')).toBe(0);
  });

  it('is negative for a zone behind Cairo', () => {
    expect(getZoneOffsetDifference(winter, 'Europe/Berlin')).toBe(-60);
  });

  it('is positive for a zone ahead of Cairo, including half hours', () => {
    expect(getZoneOffsetDifference(winter, 'Asia/Kolkata')).toBe(210);
  });
});

describe('describeZoneDifference', () => {
  it.each([
    [0, null],
    [-60, '1 hour behind'],
    [-120, '2 hours behind'],
    [210, '3 hours 30 minutes ahead of'],
    [30, '30 minutes ahead of'],
  ])('%i minutes -> %s', (minutes, expected) => {
    expect(describeZoneDifference(minutes)).toBe(expected);
  });
});

describe('day helpers', () => {
  it('adds days across month and year ends', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28');
  });

  it('formats a day in words', () => {
    // ICU versions differ on the comma after the weekday.
    expect(formatDay('2026-12-14')).toMatch(/^Monday,? 14 December 2026$/);
  });

  it.each([
    [90, '1 h 30 min'],
    [45, '45 min'],
    [120, '2 h'],
  ])('formats %i minutes as %s', (minutes, expected) => {
    expect(formatDuration(minutes)).toBe(expected);
  });

  it('turns HH:mm into minutes of the day', () => {
    expect(minutesOfDay('09:30')).toBe(570);
  });
});

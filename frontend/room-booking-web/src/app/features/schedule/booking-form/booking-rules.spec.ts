import { BookingMessages, MAX_SLOTS, SLOT_STARTS, checkBookingTimes, slotCount, slotEnd, upcomingSlots } from './booking-rules';

describe('checkBookingTimes', () => {
  const date = '2026-12-14';
  const earlyThatDay = '2026-12-14T07:00:00';
  const check = (start: string, end: string, now = earlyThatDay) => checkBookingTimes(date, start, end, now);

  it('accepts a valid booking', () => {
    expect(check('09:00', '10:00')).toEqual({ startTime: [], endTime: [] });
  });

  it('rejects an end time equal to the start time', () => {
    expect(check('10:00', '10:00').endTime).toEqual([BookingMessages.endNotAfterStart]);
  });

  it('rejects an end time before the start time', () => {
    expect(check('11:00', '10:00').endTime).toEqual([BookingMessages.endNotAfterStart]);
  });

  it('accepts 1 to 4 whole hours', () => {
    expect(check('09:00', '11:00')).toEqual({ startTime: [], endTime: [] });
    expect(check('09:00', '13:00')).toEqual({ startTime: [], endTime: [] });
  });

  it('rejects a start that is not on the hour', () => {
    expect(check('09:30', '10:30').startTime).toEqual([BookingMessages.startNotOnSlot]);
  });

  it('rejects a booking that does not last whole hours', () => {
    expect(check('09:00', '09:30').endTime).toEqual([BookingMessages.notWholeSlots]);
    expect(check('09:00', '11:30').endTime).toEqual([BookingMessages.notWholeSlots]);
  });

  it('rejects more than 4 hours', () => {
    expect(check('09:00', '13:30').endTime).toEqual([BookingMessages.tooLong]);
  });

  it('accepts the very first and very last slots of the day', () => {
    expect(check('08:00', '09:00')).toEqual({ startTime: [], endTime: [] });
    expect(check('19:00', '20:00')).toEqual({ startTime: [], endTime: [] });
  });

  it('rejects a start before 08:00', () => {
    expect(check('07:00', '08:00').startTime).toEqual([BookingMessages.outsideHours]);
  });

  it('rejects an end after 20:00', () => {
    expect(check('20:00', '21:00').endTime).toEqual([BookingMessages.outsideHours]);
  });

  it('rejects a start before the current hour (Cairo time)', () => {
    expect(check('09:00', '10:00', '2026-12-14T10:06:00').startTime).toEqual([BookingMessages.inPast]);
  });

  it('accepts the hour already under way, e.g. 10:00 at 10:06', () => {
    expect(check('10:00', '11:00', '2026-12-14T10:06:00').startTime).toEqual([]);
    expect(check('10:00', '12:00', '2026-12-14T10:59:59').startTime).toEqual([]);
  });

  it('accepts a start at the current minute', () => {
    expect(check('09:00', '10:00', '2026-12-14T09:00:00').startTime).toEqual([]);
  });

  it('rejects any time on a day that has already passed', () => {
    expect(check('10:00', '11:00', '2026-12-15T07:00:00').startTime).toEqual([BookingMessages.inPast]);
  });

  it('reports every broken rule at once', () => {
    const errors = check('07:00', '21:00', '2026-12-14T08:30:00');

    expect(errors.startTime).toEqual([BookingMessages.inPast, BookingMessages.outsideHours]);
    expect(errors.endTime).toEqual([BookingMessages.outsideHours, BookingMessages.tooLong]);
  });

  it('checks nothing about a time that is not entered yet', () => {
    expect(check('', '')).toEqual({ startTime: [], endTime: [] });
  });
});

describe('slots', () => {
  it('are the 12 one-hour slots of the working day, 08:00 to 19:00 starts', () => {
    expect(SLOT_STARTS).toEqual(['08:00', '09:00', '10:00', '11:00', '12:00', '13:00', '14:00', '15:00', '16:00', '17:00', '18:00', '19:00']);
    expect(slotEnd('08:00')).toBe('09:00');
    expect(slotEnd('19:00')).toBe('20:00');
    expect(slotEnd('10:00', 3)).toBe('13:00');
    expect(slotCount('10:00', '13:00')).toBe(3);
    expect(MAX_SLOTS).toBe(4);
  });

  it('leaves out slots that have ended (Cairo now), but keeps the one under way', () => {
    expect(upcomingSlots('2026-12-14', '2026-12-14T17:00:00')).toEqual(['17:00', '18:00', '19:00']);
    expect(upcomingSlots('2026-12-14', '2026-12-14T17:59:59')).toEqual(['17:00', '18:00', '19:00']);
    expect(upcomingSlots('2026-12-14', '2026-12-14T18:00:00')).toEqual(['18:00', '19:00']);
    expect(upcomingSlots('2026-12-14', '2026-12-14T20:00:00')).toEqual([]);
    expect(upcomingSlots('2026-12-15', '2026-12-14T17:00:00')).toEqual(SLOT_STARTS);
    expect(upcomingSlots('2026-12-13', '2026-12-14T07:00:00')).toEqual([]);
  });
});

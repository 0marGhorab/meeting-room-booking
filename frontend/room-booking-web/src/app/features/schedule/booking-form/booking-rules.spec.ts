import { BookingMessages, SLOT_STARTS, checkBookingTimes, slotEnd, upcomingSlots } from './booking-rules';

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

  it('reports exactly 4 hours as not one slot (it is not too long)', () => {
    expect(check('09:00', '13:00').endTime).toEqual([BookingMessages.notOneSlot]);
  });

  it('rejects a start that is not on the hour', () => {
    expect(check('09:30', '10:30').startTime).toEqual([BookingMessages.startNotOnSlot]);
  });

  it('rejects a booking that is not exactly 1 hour', () => {
    expect(check('09:00', '09:30').endTime).toEqual([BookingMessages.notOneSlot]);
    expect(check('09:00', '11:00').endTime).toEqual([BookingMessages.notOneSlot]);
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

  it('rejects a start in the past (Cairo time)', () => {
    expect(check('09:00', '10:00', '2026-12-14T09:01:00').startTime).toEqual([BookingMessages.inPast]);
  });

  it('accepts a start at the current minute', () => {
    expect(check('09:00', '10:00', '2026-12-14T09:00:00').startTime).toEqual([]);
  });

  it('rejects any time on a day that has already passed', () => {
    expect(check('10:00', '11:00', '2026-12-15T07:00:00').startTime).toEqual([BookingMessages.inPast]);
  });

  it('reports every broken rule at once', () => {
    const errors = check('07:00', '21:00', '2026-12-14T07:30:00');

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
  });

  it('leaves out slots that have started (Cairo now), but keeps one starting this very minute', () => {
    expect(upcomingSlots('2026-12-14', '2026-12-14T17:00:00')).toEqual(['17:00', '18:00', '19:00']);
    expect(upcomingSlots('2026-12-14', '2026-12-14T17:00:01')).toEqual(['18:00', '19:00']);
    expect(upcomingSlots('2026-12-15', '2026-12-14T17:00:00')).toEqual(SLOT_STARTS);
    expect(upcomingSlots('2026-12-13', '2026-12-14T07:00:00')).toEqual([]);
  });
});

import { BookingMessages, checkBookingTimes } from './booking-rules';

describe('checkBookingTimes', () => {
  const date = '2026-12-14';
  const earlyThatDay = '2026-12-14T07:00:00';
  const check = (start: string, end: string, now = earlyThatDay) => checkBookingTimes(date, start, end, now);

  it('accepts a valid booking', () => {
    expect(check('09:00', '10:30')).toEqual({ startTime: [], endTime: [] });
  });

  it('rejects an end time equal to the start time', () => {
    expect(check('10:00', '10:00').endTime).toEqual([BookingMessages.endNotAfterStart]);
  });

  it('rejects an end time before the start time', () => {
    expect(check('11:00', '10:00').endTime).toEqual([BookingMessages.endNotAfterStart]);
  });

  it('accepts exactly 4 hours', () => {
    expect(check('09:00', '13:00').endTime).toEqual([]);
  });

  it('rejects more than 4 hours', () => {
    expect(check('09:00', '13:30').endTime).toEqual([BookingMessages.tooLong]);
  });

  it('accepts the very first and very last slots of the day', () => {
    expect(check('08:00', '09:00')).toEqual({ startTime: [], endTime: [] });
    expect(check('19:00', '20:00')).toEqual({ startTime: [], endTime: [] });
  });

  it('rejects a start before 08:00', () => {
    expect(check('07:30', '09:00').startTime).toEqual([BookingMessages.outsideHours]);
  });

  it('rejects an end after 20:00', () => {
    expect(check('19:00', '20:30').endTime).toEqual([BookingMessages.outsideHours]);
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

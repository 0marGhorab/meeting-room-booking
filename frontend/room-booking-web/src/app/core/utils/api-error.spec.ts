import { HttpErrorResponse } from '@angular/common/http';
import {
  NETWORK_ERROR_MESSAGE,
  SERVER_ERROR_MESSAGE,
  UNKNOWN_ERROR_MESSAGE,
  VALIDATION_ERROR_MESSAGE,
  toApiError,
} from './api-error';

const httpError = (status: number, error: unknown = null) => new HttpErrorResponse({ status, error });

describe('toApiError', () => {
  it('keeps every field message of a 400, with camelCase keys', () => {
    const result = toApiError(
      httpError(400, {
        title: 'One or more validation errors occurred.',
        errors: { title: ['Title is required.'], EndTime: ['End time must be after start time.', 'Booking cannot be longer than 4 hours.'] },
      }),
    );

    expect(result).toEqual({
      status: 400,
      message: VALIDATION_ERROR_MESSAGE,
      fieldErrors: {
        title: ['Title is required.'],
        endTime: ['End time must be after start time.', 'Booking cannot be longer than 4 hours.'],
      },
    });
  });

  it('uses the detail of a 409', () => {
    const result = toApiError(httpError(409, { title: 'Booking conflict.', detail: 'This room is already booked for the selected time.' }));

    expect(result).toEqual({ status: 409, message: 'This room is already booked for the selected time.' });
  });

  it('uses the detail of a 404', () => {
    expect(toApiError(httpError(404, { detail: 'Room 99 was not found.' }))).toEqual({ status: 404, message: 'Room 99 was not found.' });
  });

  it('falls back to the title when there is no detail', () => {
    expect(toApiError(httpError(404, { title: 'Not Found' })).message).toBe('Not Found');
  });

  it('gives a network message when the server cannot be reached (status 0)', () => {
    expect(toApiError(httpError(0, new ProgressEvent('error')))).toEqual({ status: 0, message: NETWORK_ERROR_MESSAGE });
  });

  it('gives a generic message for a 500 and never shows the server body', () => {
    const result = toApiError(httpError(500, { detail: 'NullReferenceException at BookingService.cs:42' }));

    expect(result).toEqual({ status: 500, message: SERVER_ERROR_MESSAGE });
  });

  it('handles a body that is not ProblemDetails', () => {
    expect(toApiError(httpError(404, 'Not here'))).toEqual({ status: 404, message: UNKNOWN_ERROR_MESSAGE });
  });

  it('handles errors that are not HTTP errors', () => {
    expect(toApiError(new Error('boom'))).toEqual({ status: 0, message: UNKNOWN_ERROR_MESSAGE });
  });
});

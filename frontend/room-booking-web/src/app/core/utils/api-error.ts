import { HttpErrorResponse } from '@angular/common/http';
import { ApiError } from '../models/api-error';

export const NETWORK_ERROR_MESSAGE = 'Cannot reach the server. Check your connection and that the API is running.';
export const SERVER_ERROR_MESSAGE = 'Something went wrong on the server. Please try again.';
export const VALIDATION_ERROR_MESSAGE = 'Please correct the highlighted fields.';
export const UNKNOWN_ERROR_MESSAGE = 'Something went wrong. Please try again.';

/** The API's error body (RFC 9457 ProblemDetails); `errors` is present on a 400. */
interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

/**
 * Turns any error from an API call into an {@link ApiError} the UI can show:
 * a 400 keeps its per-field messages, a 404/409 uses the server's `detail`,
 * and a network failure or 5xx gets a friendly generic message (never server internals).
 */
export function toApiError(error: unknown): ApiError {
  if (!(error instanceof HttpErrorResponse)) {
    return { status: 0, message: UNKNOWN_ERROR_MESSAGE };
  }

  if (error.status === 0) {
    return { status: 0, message: NETWORK_ERROR_MESSAGE };
  }

  if (error.status >= 500) {
    return { status: error.status, message: SERVER_ERROR_MESSAGE };
  }

  const problem = asProblemDetails(error.error);

  if (error.status === 400 && problem?.errors) {
    return {
      status: 400,
      message: problem.detail ?? VALIDATION_ERROR_MESSAGE,
      fieldErrors: camelCaseKeys(problem.errors),
    };
  }

  return { status: error.status, message: problem?.detail ?? problem?.title ?? UNKNOWN_ERROR_MESSAGE };
}

function asProblemDetails(body: unknown): ProblemDetails | null {
  return typeof body === 'object' && body !== null ? (body as ProblemDetails) : null;
}

/** The API already sends camelCase keys; this also accepts `StartTime` so the mapping to form controls never depends on it. */
function camelCaseKeys(errors: Record<string, string[]>): Record<string, string[]> {
  return Object.fromEntries(
    Object.entries(errors).map(([key, messages]) => [key.charAt(0).toLowerCase() + key.slice(1), messages]),
  );
}

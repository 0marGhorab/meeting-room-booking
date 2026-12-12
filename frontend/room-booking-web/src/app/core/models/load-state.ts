import { ApiError } from './api-error';

/** The state of data loaded from the API. "Empty" is `loaded` with an empty array. */
export type LoadState<T> =
  | { status: 'loading' }
  | { status: 'loaded'; data: T }
  | { status: 'error'; error: ApiError };

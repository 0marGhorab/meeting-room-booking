/** A failed API call, reduced to what the UI needs to show. */
export interface ApiError {
  /** HTTP status; 0 when the server could not be reached. */
  status: number;
  /** A message that can be shown to the user as-is. */
  message: string;
  /** Validation messages per request field (camelCase, e.g. `startTime`), for a 400. */
  fieldErrors?: Record<string, string[]>;
}

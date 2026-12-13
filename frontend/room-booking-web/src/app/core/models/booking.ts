/**
 * Mirrors the API's `BookingResponse`. Times are Cairo office time without an offset,
 * e.g. `2026-12-14T10:00:00`; they are never converted to the browser's zone.
 */
export interface Booking {
  id: number;
  roomId: number;
  title: string;
  bookedBy: string;
  startTime: string;
  endTime: string;
  createdAt: string;
}

/** Body of `POST /api/bookings`. Times are Cairo office time strings built by `buildDateTime`. */
export interface CreateBookingRequest {
  roomId: number;
  title: string;
  bookedBy: string;
  startTime: string;
  endTime: string;
  /** 4 digits chosen by the person booking; needed to cancel. The API never returns it. */
  pin: string;
}

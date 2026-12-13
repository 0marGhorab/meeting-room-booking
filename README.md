# Meeting Room Booking

A small web application that lets employees see the office meeting rooms, check a room's bookings for a given day, book a room without clashing with an existing booking, and get a suggestion for the best free room for a group.

| Part | Stack | Folder |
|---|---|---|
| Backend | ASP.NET Core Web API (.NET 8), EF Core, SQLite | [`backend/`](backend/) |
| Frontend | Angular 21 (standalone components, signals), plain CSS | [`frontend/room-booking-web/`](frontend/room-booking-web/) |

**Quick start:** start the backend first (see [Backend: how to run](#how-to-run)), then the frontend (see [Frontend: how to run](#how-to-run-1)), and open `http://localhost:4200`.

---

## Backend

### How to run

**Prerequisites:** [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Nothing else: no database server to install.

```bash
cd backend
dotnet run --project src/RoomBooking.Api
```

- API: `http://localhost:5080`
- Swagger UI (Development only): `http://localhost:5080/swagger` (opens automatically)
- CORS allows the Angular dev server at `http://localhost:4200`

On first start the API creates a SQLite database file, `src/RoomBooking.Api/roombooking.db`, and seeds the five office rooms. To start again from an empty database, stop the API and delete that file.

**Run the tests:**

```bash
cd backend
dotnet test
```

The tests use no external services: unit tests run on SQLite in memory, and HTTP tests start the real API in memory (`WebApplicationFactory`) with a throwaway SQLite file and a fixed clock.

| Test folder | What it covers |
|---|---|
| `Services/BookingValidatorTests` | Every time rule at its boundaries (start exactly now, 08:00, 20:00, exactly 4 h, 4 h 01), combined errors, and the dependent checks that must be skipped |
| `Services/BookingServiceTests` | Every overlap case, other room/day allowed, order of checks, lock released after a conflict, a database failure or a cancellation, and **10 simultaneous requests for one slot producing exactly one booking** |
| `Services/BookingServiceQueryAndCancelTests`, `RoomServiceTests` | Schedule for one room and day (ordered, neighbouring days excluded), get by id, cancel and re-book |
| `Infrastructure/` | Cairo time conversion (winter and summer offsets, independent of the machine's zone), the JSON date converter, error mapping, the per-room locks |
| `Data/` | Seed data, foreign key enforcement, delete restriction |
| `Controllers/` | Over HTTP: every endpoint and status code, every rule's message under its field, error body shape and content type, CORS (including on error responses), Swagger, concurrent HTTP bookings (one 201, the rest 409) |

### Endpoints

| Method and path | Purpose | Success | Errors |
|---|---|---|---|
| `GET /api/rooms` | List all rooms | 200 `RoomResponse[]` | |
| `GET /api/rooms/{id}/bookings?date=yyyy-MM-dd` | A room's bookings on one office day, ordered by start time | 200 `BookingResponse[]` (empty if none) | 400 missing or malformed `date`; 404 unknown room |
| `GET /api/rooms/available?date=yyyy-MM-dd&startTime=HH:mm&endTime=HH:mm&attendees=n` | **Room suggestion** *(the optional "find free rooms" extra)*: rooms free for the whole time (1 to 4 hourly slots) with at least `attendees` seats, **best fit first** (smallest capacity, then id) | 200 `RoomResponse[]` (empty if nothing fits) | 400 missing or malformed parameter, `attendees` outside 1–1000, or a slot that breaks a booking time rule (keys `startTime` / `endTime`, same messages as `POST /api/bookings`) |
| `POST /api/bookings` | Book a room | **201** `BookingResponse` + `Location: /api/bookings/{id}` | 400 invalid input or broken rule; 404 unknown room; 409 overlap |
| `GET /api/bookings/{id}` | Get one booking *(not in the spec, see below)* | 200 `BookingResponse` | 404 unknown booking |
| `DELETE /api/bookings/{id}` | Cancel a booking, with its 4-digit PIN in the `X-Booking-Pin` header | **204** | 404 unknown booking; 400 PIN missing or not 4 digits (key `pin`); 403 wrong PIN, or a booking made before PINs; 429 after 5 wrong PINs for that booking (15 minutes) |

Example request:

```http
POST /api/bookings
Content-Type: application/json

{ "roomId": 1, "title": "Sprint planning", "bookedBy": "jane@example.com",
  "startTime": "2026-12-14T10:00", "endTime": "2026-12-14T11:00", "pin": "4826" }
```

```http
DELETE /api/bookings/7
X-Booking-Pin: 4826
```

Controllers only bind the request, call one service method and return the result; status codes for errors come from the global exception handler (see [Error contract](#error-contract)). Every action declares its responses with `[ProducesResponseType]`, so Swagger shows them all.

### Configuration

All settings are in `src/RoomBooking.Api/appsettings.json` and can be overridden per environment (`appsettings.{Environment}.json`) or with environment variables (`:` becomes `__`):

| Setting | Default | Purpose |
|---|---|---|
| `ConnectionStrings:RoomBooking` | `Data Source=roombooking.db` | SQLite database file |
| `Office:TimeZoneId` | `Africa/Cairo` | Office time zone (IANA id) for all booking times |
| `Cors:AllowedOrigins` | `["http://localhost:4200"]` | Frontend origins allowed to call the API |

For example, to allow a frontend on another port: `Cors__AllowedOrigins__0=http://localhost:4300 dotnet run --project src/RoomBooking.Api`.

### Project structure

```
backend/
├── RoomBooking.sln
├── src/RoomBooking.Api/
│   ├── Controllers/      Thin HTTP layer: bind, call a service, return
│   ├── Services/         Booking rules and use cases
│   ├── Data/             EF Core DbContext, configuration, seeding
│   ├── Models/           EF Core entities (never returned by the API)
│   ├── Dtos/             Request and response contracts
│   ├── Exceptions/       Domain exceptions mapped to HTTP status codes
│   └── Infrastructure/   Cross-cutting pieces (Time/: office clock and JSON converter; Errors/: global error handling; Locking/: per-room locks)
└── tests/RoomBooking.Tests/   xUnit tests
```

### Decisions and tradeoffs

| Decision | Alternatives considered | Why chosen | Tradeoff |
|---|---|---|---|
| Single API project organised by folders, plus one test project | Layered solution (Api / Application / Domain / Infrastructure projects), Clean Architecture | The domain is small (two entities, six endpoints). Folders give the same separation of concerns (thin controllers, services, data access) without the ceremony of extra projects and cross-project wiring. Easier for a reviewer to navigate. | Layer boundaries are enforced by convention, not by project references, so nothing stops a controller from using the `DbContext` directly. If the domain grew, I would split into projects. |
| Plain xUnit `Assert` | FluentAssertions | No extra dependency; FluentAssertions v8+ is under a commercial licence. | Slightly less readable assertion messages. |
| Backend and frontend in sibling folders (`backend/`, `frontend/`) of one repository | Separate repositories, or the .NET solution at the repo root | The assessment asks for both projects in one repository; sibling folders keep each toolchain self-contained. | One extra `cd` in the run instructions. |
| HTTP only on a fixed port (5080) in the launch profile | Default template HTTPS profile with redirection | Runs on a clean machine without trusting a dev certificate; fixed port so the Angular app knows where to call. | Not suitable for production as-is; HTTPS would be terminated by a reverse proxy there. |
| SQLite file database | EF Core InMemory provider | Real relational behaviour: foreign keys, `ON DELETE RESTRICT`, indexes and real SQL translation. Bookings survive a restart. Tests use SQLite in memory too, so they exercise the same provider as production. The InMemory provider enforces no constraints and is [discouraged by Microsoft for testing](https://learn.microsoft.com/ef/core/testing/choosing-a-testing-strategy#inmemory-provider). | A file appears on disk; SQLite allows a single writer at a time (fine at this scale). |
| `EnsureCreated()` at startup | EF Core migrations applied with `Database.Migrate()` | Zero setup and no generated migration files for a two-table schema that is created fresh on every clean clone. | `EnsureCreated` cannot evolve an existing schema: after a model change the `.db` file must be deleted. A real product would switch to migrations before its first release. |
| Rooms seeded with `HasData` (fixed Ids) | Seeding in code at startup when the table is empty | Seed data is part of the model, so it is applied by `EnsureCreated` and would be applied by migrations unchanged. Fixed Ids give the frontend and tests stable room ids. | Changing the seed means changing the model. |
| Booking times stored as `DateTime` holding office wall-clock time (`Africa/Cairo`, `DateTimeKind.Unspecified`) | `DateTimeOffset`, or `DateTime` in UTC | The booking rules ("08:00 to 20:00", "same day") are about the office's local day, so storing local wall-clock time makes the rules and the "bookings on a day" query direct comparisons. EF Core's SQLite provider cannot translate comparisons or ordering on `DateTimeOffset`, while `DateTime` is stored as sortable ISO-8601 text and compares correctly in SQL. | Times are only meaningful together with the office time zone; a multi-office version would need a zone per room or UTC storage. |
| `ON DELETE RESTRICT` from `Booking.RoomId` to `Room` | Cascade delete | Deleting a room should never silently erase its bookings. | Removing a room requires dealing with its bookings first. |
| One composite index on `(RoomId, StartTime, EndTime)` | No index, or separate indexes | Covers both queries the API runs: the overlap check and the per-room, per-day schedule. | None at this size. |
| Room suggestion ranks free rooms by **best fit** (smallest room that holds the group) and returns all of them, not only the best | Returning only one room; ranking by floor or name | Keeps big rooms free for big groups; the client shows the best one and can list the alternatives. Date and times are separate query params (`date`, `startTime`, `endTime`) so nothing is parsed as a zone-dependent `DateTime` from a query string. The slot is checked with the same validator rules (`BookingValidator.ValidateSlot`) and the same overlap query (`BookingQueries.Overlapping`) as creating a booking, so a suggested room can really be booked. | A suggestion is a snapshot: someone may book the room first, and then `POST` returns 409. |
| Field length limits defined once as constants on the entities (`Room.NameMaxLength`, `Booking.TitleMaxLength`, `Booking.BookedByMaxLength`) | Duplicating the numbers in the validator | The database configuration and the request validator share one source. | SQLite does not enforce `TEXT` lengths, so the limits are enforced by the validator, not the database. |

### Time handling

The office is in Cairo, and every booking rule ("not in the past", "08:00 to 20:00", "same day") is about the office's local clock. So the backend works in **office wall-clock time** everywhere.

| Decision | Alternatives considered | Why chosen | Tradeoff |
|---|---|---|---|
| All booking times are office wall-clock time in `Africa/Cairo` (IANA id from configuration, `Office:TimeZoneId`), as `DateTime` with `Kind = Unspecified` | Store and compare in UTC, converting at the edges | The rules are phrased in local time; working in local time keeps them direct and readable (`start.TimeOfDay >= 08:00`). Storage reasoning is in the data-layer rows above. | Times carry no offset, so their meaning depends on the configured zone. |
| Business code never calls `DateTime.Now`/`UtcNow`; it asks `IClock.OfficeNow` | Call `DateTime.Now` directly | Tests can freeze "now" (`FakeClock`), and the server machine's own zone never leaks in: `OfficeClock` reads only the UTC instant from .NET's `TimeProvider` and converts it to Cairo. | One extra abstraction. |
| Offset-less input is taken as Cairo time; input with `Z` or an offset is **converted** to Cairo time | Reject offsets; or rely on default binding | Friendly to both kinds of client: an Angular `datetime-local` value (`2026-12-14T10:00`) is used as-is, and a client sending `2026-12-14T08:00:00Z` still lands on the correct office time (10:00). A custom `JsonConverter<DateTime>` is needed because default `DateTimeOffset` binding assumes the **server's** zone when no offset is sent, and default `DateTime` binding converts offsets to the server's local time. | Clients must know that offset-less values mean office time (documented here and in Swagger). |
| Responses always return times without an offset (`2026-12-14T10:00:00`) | Return with `+02:00` | Matches what the client sent and what the schedule shows; no conversion needed in the browser. | A client in another zone must know the values are office time. |
| Only strict ISO 8601 is accepted (`2026-12-14T10:00`, seconds optional) | Culture-dependent parsing | No ambiguity between `12/11` and `11/12`. | Other formats return an error. |

**Frontend responsibility:** the browser's clock and zone can differ from the office's. The UI should present and send times as office time, and should not compute "is this in the past" from the browser clock alone; the server's check is the one that counts.

### Dependency injection lifetimes

| Service | Lifetime | Why |
|---|---|---|
| `AppDbContext` | Scoped | One unit of work per request; `DbContext` is not thread-safe. |
| `IBookingService` → `BookingService` | Scoped | Uses the scoped `DbContext`. |
| `IRoomService` → `RoomService` | Scoped | Uses the scoped `DbContext`. |
| `IClock` → `OfficeClock` | Singleton | Stateless; the time zone is resolved once at startup. |
| `IRoomLockProvider` → `RoomLockProvider` | **Singleton (required)** | Every request must get the same lock per room, or nothing is serialised (see [Preventing double bookings](#preventing-double-bookings-under-concurrency)). |
| `BookingValidator` | Singleton | Stateless; depends only on the singleton `IClock`. |
| `GlobalExceptionHandler` | Singleton | Registered by `AddExceptionHandler`; depends only on singletons. |

No singleton depends on a scoped service; ASP.NET Core checks this at startup in Development (scope validation), and the app starts cleanly.

### Assumptions

- **All times are Cairo office time.** See [Time handling](#time-handling).
- **"Can't be made in the past" allows the hour already under way:** a booking may start at the beginning of the current slot, so at 10:06 the free 10:00–11:00 slot can still be booked (a meeting starting now shouldn't need to wait for 11:00). Anything starting before the current hour (09:00 at 10:06) is in the past. The stricter reading, `start >= now`, would hide the slot you are standing in.
- **Working hours are 08:00 to 20:00 every day**, weekends included; the spec doesn't mention weekends or holidays.
- **No users or authentication.** Instead, **each booking has a 4-digit PIN** chosen by the person booking; only someone who knows it can cancel the booking. `bookedBy` is still free text, not an identity.
- **`date` is required** on `GET /api/rooms/{id}/bookings`. A missing or malformed date returns 400 rather than silently defaulting to today: the frontend always knows which day it is showing, and a silent default would hide client bugs (and "today" depends on whose clock).
- **A booking with an unknown `roomId` returns 404**, with "Room {id} was not found.", the same as the schedule endpoint. Many APIs return 400 here instead, since the problem is a value inside the request body rather than the URL. I chose 404 because the request is well-formed; it refers to a resource that does not exist, and the frontend can tell this apart from a broken rule. It is only checked after the request passes validation, so a request with other errors still gets one complete 400.
- **"Bookings on a day" means bookings that start on that day**, which is the same as bookings within that day because a booking cannot cross midnight.
- **Cancelling deletes the booking** (hard delete). There is no history of cancelled bookings.
- **Rooms are fixed.** Five rooms are seeded; there is no room management, as the assessment says.
- **`CreatedAt` is set by the server** when a booking is created and is never accepted from the client.

### Booking rules

All times are Cairo office time. The rules that need no database are checked by `BookingValidator` (`Services/`); the limits live in `BookingRules` and the messages in `BookingErrors`.

| # | Rule | Accepted | Rejected | Error (field: message) |
|---|---|---|---|---|
| – | All fields are required; `title` and `bookedBy` are trimmed, blank counts as missing; max 100 / 254 characters | | `"title": "   "` | `title`: "Title is required." |
| 2 | End strictly after start | 10:00 → 10:01 | 10:00 → 10:00, 11:00 → 10:00 | `endTime`: "End time must be after start time." |
| 2 | Not in the past: start is not before the current hour | 10:00 at 10:06 (the hour under way) | 09:00 at 10:06 | `startTime`: "Booking start time cannot be in the past." |
| – | **PIN** for cancelling: exactly 4 ASCII digits | `"0427"` | missing, `"123"`, `"12a4"`, `"١٢٣٤"` | `pin`: "PIN is required." / "PIN must be exactly 4 digits." |
| 3 | Same day | 09:00 → 10:00 | 23:00 → 01:00 next day | `endTime`: "Booking must start and end on the same day." |
| 3 | Within 08:00 to 20:00 | 08:00 → 09:00, 19:00 → 20:00 | 07:00 → 08:00 (on `startTime`), 20:00 → 21:00 (on `endTime`) | "Bookings must be between 08:00 and 20:00." |
| 4 | At most 4 hours | 09:00 → 13:00 | 09:00 → 13:01 | `endTime`: "Booking cannot be longer than 4 hours." |
| – | **1-hour slots** (product decision, see below): start on the hour | 09:00 | 09:30, 09:00:30 | `startTime`: "Start time must be on the hour, e.g. 09:00." |
| – | **1-hour slots**: whole hours (1 to 4 consecutive slots) | 09:00 → 10:00, 09:00 → 11:00 | 09:00 → 09:30, 09:00 → 11:30 | `endTime`: "Booking must last whole hours, e.g. 09:00 to 11:00." |
| 1 | No overlap with another booking in the same room; back-to-back allowed | existing 10:00 → 11:00: new 09:00 → 10:00, 11:00 → 12:00, or 10:00 → 11:00 in another room | 10:30 → 11:30, 09:30 → 12:00 (contains it), 10:15 → 10:45 (inside it), 10:00 → 11:00 (identical) | **409** `detail`: "This room is already booked for the selected time." |

**Which checks run together.** Every *independent* error is reported in one 400, so the user can fix everything at once (e.g. a missing title, a start in the past and a 5-hour duration all come back together). A check that only makes sense when another one passes is skipped, so the user never gets a misleading second error:

- The 4-hour check runs only when end is after start (a negative duration is not "too long").
- The "whole hours" check runs only when end is after start, on the same day, and not already too long (a 5½-hour booking is reported as too long, once).
- The working-hours check runs only when start and end are on the same day (23:00 → 01:00 is a same-day problem; reporting "outside 08:00 to 20:00" too would be noise).
- Time checks need both times; a missing end time still lets the "in the past" check run on the start time.

| Decision | Alternatives considered | Why chosen | Tradeoff |
|---|---|---|---|
| Collect all independent errors into one 400 | Stop at the first error | The user fixes the form in one go, not by trial and error. | Dependent checks have to be skipped explicitly (above). |
| Error keys are the request's JSON field names (`startTime`, `endTime`) | One flat list of messages | The frontend can show each message under its field. | A rule involving two fields has to pick one key: duration and same-day errors go on `endTime`; a working-hours error goes on the field that is outside the hours. |
| The validator returns a `ValidatedBooking` with non-nullable, trimmed values | Pass the nullable request on to the service | After validation the service works with values that are guaranteed present; no `!` sprinkled through the booking logic. | One more small record. |
| **1-hour slots on the hour** (08:00–09:00 … 19:00–20:00); a booking is **1 to 4 consecutive slots** (e.g. 10:00–13:00), enforced by the server (`BookingRules.SlotLength`) and mirrored in the client | Any minute up to 4 hours (the spec's minimum); exactly one slot per booking; several separate slots booked at once | A product decision: 12 fixed slots a day make the schedule easy to read and book in a few clicks, and no client can create odd times like 09:07 to 09:53 that would fragment the day. Consecutive slots become **one** booking, so a meeting stays one row in the schedule and the spec's 4-hour limit still means something. Enforcing it on the server keeps the API and the UI consistent. | A 30-minute meeting takes a full hour; two separate meetings are two bookings. Changing `SlotLength` (server) and `SLOT_MINUTES` (client) changes the grid. The overlap check stays general, so bookings already stored with other lengths still block the slots they touch. |
| `bookedBy` accepts a name or an email, with no format check | Validate as email | The spec says "name or email". | No guarantee the value can be used to contact someone. |

#### Rule 1: overlap check

Two bookings in the same room overlap when **each one starts before the other one ends**:

```csharp
existing.RoomId == new.RoomId && existing.StartTime < new.EndTime && existing.EndTime > new.StartTime
```

This single condition covers every case: overlapping the start or the end, containing, being contained, and identical times. The comparisons are **strict** (`<`, `>`), so a booking that ends at 10:00 and one that starts at 10:00 share only an instant and do not overlap: back-to-back bookings are allowed, as the spec requires. The query runs in SQL against the `(RoomId, StartTime, EndTime)` index.

**Order of checks in `BookingService.CreateAsync`:** (1) the validator, with no database access; (2) does the room exist (404); (3) take the room's lock; (4) the overlap check and the insert; (5) release the lock in `finally`. An invalid request never touches the database or the lock, and the lock is held only for the short check-and-insert step.

#### Preventing double bookings under concurrency

Checking for overlap and then inserting is a classic *check-then-act* race: two requests for the same slot can both run the check before either inserts, both see a free slot, and both insert. A test that removes the lock reproduces this: 10 simultaneous requests for the same slot created up to **7 bookings**. With the lock, exactly one succeeds and the other nine get a 409, every time.

| Option | How it works | Why not chosen here |
|---|---|---|
| **Per-room `SemaphoreSlim` (chosen)** | A singleton `RoomLockProvider` holds one `SemaphoreSlim(1, 1)` per room in a `ConcurrentDictionary`; only the check-and-insert step runs under it | Chosen: simple, easy to test, and different rooms never wait for each other. |
| Serializable transaction | The database rejects or serialises transactions that read the same range | SQLite locks the whole database for a write transaction, and retrying on conflict adds complexity; other databases behave differently. |
| Database constraint | e.g. a PostgreSQL exclusion constraint on `(room, tsrange)`, which makes overlap impossible at the storage level | The strongest guarantee, but SQLite has no range types or exclusion constraints. It's the first thing I'd add with PostgreSQL. |
| Optimistic concurrency | A version/row-count token per room, checked on save, retry on conflict | Needs a per-room "version" row and retry logic; more moving parts for the same result at this scale. |
| Pessimistic row lock | `SELECT ... FOR UPDATE` on the room row | SQLite does not support row-level locks. |
| Distributed lock | e.g. Redis or a database advisory lock | Only needed with several API instances; adds infrastructure. |

**Why the lock provider must be a singleton.** The locks only work if every request for room 1 gets the *same* `SemaphoreSlim`. If `RoomLockProvider` were scoped (one per request), each request would create its own dictionary and its own semaphore, always acquire it immediately, and nothing would be serialised: the race would be back, silently. It holds no request state and does not depend on the scoped `DbContext`, so a singleton is safe.

**Why `SemaphoreSlim` and not `lock`.** The critical section awaits the database (`await AnyAsync`, `await SaveChangesAsync`), and C# does not allow `await` inside a `lock` block; `SemaphoreSlim.WaitAsync` waits without blocking a thread. It is released in `finally`, so a conflict, a database error or a cancelled request never leaves a room locked (covered by tests).

### Error contract

Every error response is an [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) `ProblemDetails` JSON body (`Content-Type: application/problem+json`) with a `traceId` for finding the request in the logs. The frontend shows `errors` (per field) for a 400, and `detail` for everything else.

| Status | When | Body |
|---|---|---|
| **400** Bad Request | Invalid input: a missing field, a broken booking rule, malformed JSON, a value of the wrong type, an invalid date | `ValidationProblemDetails`: `errors` maps each field to **all** of its messages |
| **404** Not Found | Unknown room or booking | `ProblemDetails` with a `detail` message |
| **409** Conflict | The slot overlaps an existing booking in the same room | `ProblemDetails` with a `detail` message |
| **415** Unsupported Media Type | `POST` body that is not `application/json` | `ProblemDetails` |
| **500** Internal Server Error | Anything unexpected (logged on the server) | Generic `ProblemDetails`; no exception message, type or stack trace |

Responses the framework would otherwise send with an empty body (a 404 for a URL that matches no route, a 415, a 405) also get a `ProblemDetails` body, so the frontend only ever has to handle one shape. If the client disconnects mid-request, the cancellation is logged at Information level with status 499 rather than as a server error.

**400: validation**

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "title": ["Title is required."],
    "endTime": ["End time must be after start time."]
  },
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

Errors from reading the request (before any booking rule runs) use the same shape: an unparseable date gives `"startTime": ["Invalid date and time. Use ISO 8601, for example 2026-12-14T09:00."]`, a wrong type gives `"roomId": ["The value of 'roomId' is not valid."]`, and broken JSON gives `"body": ["The request body is not valid JSON."]`.

**409: conflict** (404 has the same shape, e.g. `"detail": "Room 42 was not found."`)

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Booking conflict.",
  "status": 409,
  "detail": "This room is already booked for the selected time.",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

**500: unexpected**

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.6.1",
  "title": "An unexpected error occurred.",
  "status": 500,
  "detail": "Something went wrong on our side. Please try again later.",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

#### Error handling decisions

| Decision | Alternatives considered | Why chosen | Tradeoff |
|---|---|---|---|
| Services throw `ValidationException`, `NotFoundException`, `ConflictException`; one global `IExceptionHandler` maps them to status codes | Result objects (`Result<T>` / `OneOf`) returned from services and mapped in each controller | Controllers stay one line per action, and the HTTP mapping lives in one place. Easy to follow for a small API. | A common view is that *expected* outcomes (a taken slot) shouldn't be exceptions: exceptions are invisible in method signatures and slower. At this request volume the cost is irrelevant; in a larger codebase I would consider result objects so the possible failures show up in the type system. |
| Request DTO properties are all nullable, and the service's validator reports missing fields | `[Required]` data annotations and the automatic 400 | All problems with a request (missing fields **and** rule violations) come back together in one response, in one shape, from one place. | Required-ness is not visible as attributes on the DTO; it's in the validator. |
| Keep `[ApiController]`'s automatic 400 for errors while reading the request, with a custom `InvalidModelStateResponseFactory` | Suppress it (`SuppressModelStateInvalidFilter`) and check `ModelState` in every action or in a filter | With all-nullable properties the automatic 400 only fires when the request can't be read at all (bad JSON, wrong type, bad date). The factory reshapes it to match the validator: plain field names (`startTime`, not `$.startTime`) and no .NET type names in messages. | System.Text.Json's messages are recognised by their text to replace them, which could need adjusting on a framework upgrade (covered by tests). |
| Added `GET /api/bookings/{id}` (not in the spec) | Point `Location` at a URL that doesn't exist, or at the room's schedule | A `201 Created` should give the URL of the new resource in `Location`; without this endpoint, following it would return 404. It's a few lines and is also used by the tests. | One endpoint beyond the spec. |
| `date` declared as `DateOnly?` with `[Required]` | `[BindRequired] DateOnly` | With `[BindRequired]`, a malformed date is reported twice ("is not valid" **and** "is required"); `[Required]` validation runs only when binding succeeded, so the user gets exactly one message. | The controller has to use `date!.Value`, after the framework has already rejected a missing date. |
| **A 4-digit PIN per booking protects cancelling.** Only a salted PBKDF2-SHA256 hash is stored (`BookingPin`, 100,000 iterations, random salt per booking, constant-time compare); the PIN is never returned. It is sent on cancel in an `X-Booking-Pin` **header**, not the URL, so it doesn't end up in logs or history | User accounts and sign-in; a random secret link emailed to the booker; storing the PIN as plain text | Stops anyone from cancelling someone else's booking without adding accounts to an app that has none. A hash means a leaked database doesn't reveal PINs directly. | 10,000 possible PINs is a small space: an offline attack on a stolen database is easy, and online guessing is only stopped by the limiter below. A forgotten PIN means the booking can't be cancelled through the app (an admin would delete it). |
| **5 wrong PINs lock cancelling that booking for 15 minutes** (`PinAttemptLimiter`, per booking, in memory); 429 with a message | Rate limiting per IP; no limit | Per booking is what protects the PIN: guessing 10,000 PINs at 5 per 15 minutes takes weeks. Per-IP limits are easy to get around by changing address. | Someone can lock the real owner out of cancelling for 15 minutes by guessing wrong on purpose. The counters reset on restart and aren't shared between server instances. |
| Cancel checks the PIN, then runs one atomic `DELETE ... WHERE Id = @id` (`ExecuteDeleteAsync`), without the room lock. Order of checks: 404 unknown booking, 400 malformed PIN, 403 no PIN stored, 429 locked, 403 wrong PIN | Load the entity, then remove it, under the lock | Removing a booking can only free a slot, so it can never cause a double booking; a create running at the same moment sees either state, both correct. 404 first, so an unknown id is reported the same way with or without a PIN. | The PIN check and the delete are two statements; if the booking disappears in between, the delete reports 404. |
| Existing databases get the new `PinHash` column at startup (`DatabaseInitializer`, `ALTER TABLE ... ADD COLUMN` when missing) | Delete and recreate the database; EF migrations | `EnsureCreated` never changes an existing database, so without this an old `roombooking.db` would crash on the first query. | Bookings made before PINs have none, and **cannot be cancelled through the API** (403 "This booking has no PIN…"), rather than being cancellable by anyone. Delete the database file to start clean. |
| CORS: one named policy whose allowed origins come from configuration (`Cors:AllowedOrigins`), limited to `GET`, `POST`, `DELETE` and the `Content-Type` and `X-Booking-Pin` headers, exposing `Location` | `AllowAnyOrigin()` / `AllowAnyMethod()` / `AllowAnyHeader()` | Any website could otherwise call the API from a user's browser. Configuration means each environment (local, Docker, production) lists its own frontend without a code change. Exposing `Location` lets the frontend read the URL of a new booking. | Each new frontend URL must be added to configuration. |
| `UseStatusCodePages()` together with `AddProblemDetails()` | Leave framework errors with empty bodies | Found by the end-to-end tests: a 415 and a 404 for an unknown URL had **no body**, so the frontend would have had two error shapes to handle. | None. |
| A client disconnect (`OperationCanceledException` with `RequestAborted` set) is logged at Information, status 499 | Treat it like any other exception | It is not a server fault; logging it as an error would hide real errors in noise. A cancellation the client did *not* cause (e.g. an internal timeout) is still a 500. | None. |
| Error responses carry CORS headers too (covered by a test) | | The browser hides the body of a cross-origin response without them, so the frontend could not show "This room is already booked" from a 409. | None. |
| Swagger descriptions come from the code's `///` comments (`GenerateDocumentationFile`) | Separate API documentation | One source of truth; every endpoint shows its purpose and all its status codes. | Compiler warning 1591 (missing comments) is turned off so not every member needs a comment. |
| Entities are never returned; responses go through `RoomResponse` / `BookingResponse` and one `DtoMappings` class | Return entities, or use AutoMapper | No accidental exposure of new entity fields; explicit mapping of two small types needs no library. | A few lines of hand-written mapping. |

### Known limitations

- The schema is created with `EnsureCreated`, so a model change needs the `roombooking.db` file deleted (no migrations).
- SQLite file database: one writer at a time, single machine.
- **The double-booking protection works for a single API instance only.** The per-room locks live in the process's memory; two instances behind a load balancer would each have their own locks. Scaling out needs a database constraint or a distributed lock.
- **The lock dictionary never shrinks.** One small semaphore per room is kept for the life of the process. That's fine for a fixed set of five rooms; with thousands of dynamic rooms, entries would need to be evicted.
- **Daylight saving time edge cases.** Egypt observes DST again since 2023 (late April to late October, UTC+3; tests cover both UTC+2 and UTC+3). Office hours 08:00 to 20:00 are far from the midnight transitions, so normal bookings are unaffected. But an input with `Z` or an offset that falls in the skipped or repeated hour is converted using the time zone rules of the machine, and the `4 hours` limit is measured in wall-clock time, not elapsed time.
- **Time zone data comes from the operating system.** Windows and most Linux images have `Africa/Cairo`; a minimal container image would need `tzdata` installed. A missing or unknown zone stops the API at startup with a clear message, never silently falling back to the server zone.
- **Swagger shows every `CreateBookingRequest` field as optional**, because the properties are nullable on purpose (see [Error handling decisions](#error-handling-decisions)); the validator enforces them. A small Swagger schema filter could mark them required in the documentation.
- A malformed `date` query value gets ASP.NET Core's standard message ("The value 'tomorrow' is not valid."), without the `yyyy-MM-dd` hint that a missing date gets.
- No logging beyond ASP.NET Core's defaults and unexpected exceptions; no metrics or health endpoint.

### What I would improve with more time

- Switch from `EnsureCreated` to EF Core migrations.
- **Guarantee no overlap in the database itself**, e.g. move to PostgreSQL with an exclusion constraint (`EXCLUDE USING gist (room_id WITH =, tsrange(start_time, end_time) WITH &&)`), so double bookings are impossible even with several API instances or a bug in the application code.
- **Temporary holds:** reserve a slot for a few minutes while the user fills in the form, so they don't lose it at submit time.
- **Authentication and ownership:** know who is booking, fill `bookedBy` from the signed-in user, and only let the owner (or an admin) cancel a booking. This would replace the PIN.
- **Admin cancel** for bookings whose PIN is forgotten, and for those made before PINs.
- Soft-delete cancelled bookings (keep who cancelled and when) instead of deleting them.
- Weekend and public holiday rules, and working hours per room, read from configuration.
- A `GET /api/time` endpoint returning the office's current time and zone, so the frontend can show a Cairo clock and warn users whose browser is in a different zone.
- Observability: structured logging of each booking created and cancelled, a `/health` endpoint, request metrics.
- Pagination or a date range on the schedule endpoint if rooms ever have many bookings per day (today a day holds at most 12 hours of bookings).
- Run in Docker (API and frontend together with `docker-compose`).

### How I would extend this

- **Smarter suggestions:** today `GET /api/rooms/available` ranks by best fit only. It could also offer the nearest free slot when nothing fits the requested time, or prefer a floor.
- **Recurring bookings** (every Monday 10:00): validate and check overlap for every occurrence inside one lock, and create all or none.
- **Several offices**: move the time zone and working hours from configuration onto an `Office` entity that rooms belong to; the validator would take them from the room instead of `BookingRules`.
- **Scale out**: replace `RoomLockProvider` (it's behind `IRoomLockProvider`) with a database constraint or a distributed lock; nothing else in the booking flow changes.

---

## Frontend

### How to run

**Prerequisites:** [Node.js](https://nodejs.org/) 20.19+, 22.12+ or 24+ (npm comes with it).

1. Start the API first (see [Backend: how to run](#how-to-run)); it listens on `http://localhost:5080` and allows CORS from `http://localhost:4200`.
2. In a second terminal:

```bash
cd frontend/room-booking-web
npm install
npm start
```

3. Open `http://localhost:4200`.

The API address is set in `src/environments/environment.development.ts` (`npm start`) and `src/environments/environment.ts` (`npm run build`).

**Run the tests** (Vitest, headless, no browser needed):

```bash
cd frontend/room-booking-web
npm test -- --watch=false
```

### Project structure

```
frontend/room-booking-web/src/
├── environments/              apiBaseUrl per build (development / production)
└── app/
    ├── core/                  No UI: config, models, API services, utils (errors, Cairo time)
    ├── features/
    │   ├── rooms/             room-list: the rooms page
    │   ├── schedule/          room-schedule-page, booking-list (with cancel), booking-form (+ booking-rules)
    │   └── suggestion/        room-suggestion: the floating "Find a room" widget
    └── shared/                Small reusable components (office clock, time zone warning, error panel)
```

Routes: `/` redirects to `/rooms`; `/rooms` lists the rooms; `/rooms/:id?date=yyyy-MM-dd` shows a room's schedule for a day with the booking form on the same page (optional `&start=HH:mm&end=HH:mm` select those slots in the form). Unknown URLs go to `/rooms`.

**What the tests cover** (129 tests, `*.spec.ts` next to each file):

| Area | Covered |
|---|---|
| `core/utils` | `toApiError` for 400 / 404 / 409 / network (0) / 500 / non-HTTP errors; `buildDateTime` never adds `Z`; Cairo time in winter and summer; zone offset differences |
| `core/services` | Every call's URL, method, body and query params with `HttpTestingController` |
| Rooms page | Data, loading, empty, error + Retry |
| Schedule page and list | Loads the URL's date, default today, date change and previous / next day update the URL and reload, day bar position and free time, empty, 404 "Room not found", Retry, **stale response ignored**, prefilled times |
| Booking form and rules | Each rule (end <= start, over 4 h, not on the hour, not whole hours, outside 08:00–20:00, past start, PIN required and 4 digits only), all errors together; the slot picker offers only 08:00–19:00 starts, hides hours that have ended but keeps the one under way, marks booked slots and can't pick them, extends a selection on either side up to 4 h, shrinks from either end, never across a booked slot, sends several hours as one booking; payload format, submit disabled in flight, 400 mapped to fields, 409 keeps values and refreshes, success resets, zone warning only when offsets differ |
| Cancel | Asks for the PIN; "Yes, cancel" disabled until 4 digits, digits only; No does nothing; cancel sends the PIN and reloads; wrong PIN (403), lockout (429) and a 400 keep the panel open with the message; buttons disabled in flight; network failure; 404 reloads |
| Clock | Cairo time, offset and date shown, analog hand angles, ticks every second, timer cleared on destroy (fake timers) |
| Room suggestion | Open/close (button, Escape), request sent, best match + alternatives, "Book it" link with times, nothing fits, client rule checks, 400 messages, in-flight state |

### Visual design

A warm, editorial look ("Cairo lobby") instead of a default admin style, built with plain CSS and system fonts only (no UI library, no web fonts):

- **Design tokens** in `src/styles.css`: ivory background, ink text, terracotta accent; serif display type (Palatino / Iowan) over a system sans; shared classes for cards, buttons, inputs, notices and loading skeletons, so component stylesheets stay small.
- **A colour story per room** (`shared/room-tone.ts` → `tone-0` … `tone-4`): Nile teal, Pyramids sand, Luxor terracotta, Aswan dusk, Alexandria sea, with a row of lobby arches. Used on the room cards, the schedule hero and the room finder.
- **Floating office clock** (bottom left): an analog face with hour, minute and second hands plus a digital readout, the Cairo UTC offset and the date, on frosted glass.
- **Schedule:** previous / next day and Today buttons, a 08:00–20:00 day bar showing booked time and how much is free, agenda rows with duration and initials, and the booking form in a sticky card with a slot picker (click neighbouring hours to book up to 4 in a row).
- Skeleton placeholders while loading, visible focus rings, `prefers-reduced-motion` respected, responsive down to phone width (compact clock and finder button).

### Decisions and tradeoffs

| Decision | Alternatives considered | Why chosen | Tradeoff |
|---|---|---|---|
| Angular 21 (LTS) | Angular 22 (latest) | Angular 22 needs Node 22.22+; 21 runs on Node 20.19+, 22.12+ and 24+, so it works on more reviewers' machines as they are. It has everything used here: standalone components, signals, `@if`/`@for`, zoneless change detection. | Not the very latest major. |
| Vitest with jsdom (Angular 21's default) | Karma + headless Chrome | The default for new Angular projects; no browser needed to run the tests, so it works on any machine and in CI. | Not a real browser: layout and real browser APIs are not exercised (end-to-end tests would cover that). |
| All HTTP calls go through `RoomService` and `BookingService`; components never inject `HttpClient`. Typed interfaces mirror the backend DTOs | Calling `HttpClient` from components | One place per resource for URLs and types; components can be tested with a fake service. | A thin layer that mostly forwards calls. |
| One `toApiError()` helper turns any failed call into `{ status, message, fieldErrors? }` | An `HttpInterceptor` | Explicit and easy to test; each caller decides what to do with the error (a form maps `fieldErrors` to its controls, a list shows a Retry button). A 400 keeps every field message; 404/409 use the server's `detail`; a network failure (status 0) or a 5xx gets a friendly generic message and never server internals. | Each `catchError`/`error:` handler calls the helper itself. With more endpoints I would move it to an interceptor. |
| **Booking times are strings, never `Date` objects.** The payload is built by string concatenation: `buildDateTime('2026-12-14', '10:00')` → `2026-12-14T10:00:00` | `new Date(...)` and `toISOString()` | The API treats a time without an offset as Cairo office time. `toISOString()` converts to UTC: a user in Cairo picking 10:00 in winter would send `08:00:00.000Z`, and a user in another zone would shift by their own offset. Plain strings can't be shifted by accident. Times from the API are shown by slicing the string (`10:00`), not by parsing it into the browser's zone. | String handling instead of date objects; the helpers validate the format. |
| Cairo time is read with `Intl.DateTimeFormat` and `timeZone: 'Africa/Cairo'` (`getCairoNow`, `getCairoToday`) | A date library (date-fns-tz, Luxon) | No extra library; `Intl` knows Cairo's daylight saving rules from the browser. | Fiddlier than a library API, so it is covered by tests in winter (UTC+2) and summer (UTC+3). |
| Every data load is a `LoadState<T>` signal: `loading`, `loaded` (empty is `loaded` with `[]`) or `error`, rendered with one `@if` chain | Separate `loading`/`error`/`data` signals | Impossible combinations (loading *and* error) can't be represented; the template narrows the type in each branch. Errors show a shared `ErrorPanel` with a Retry button. | None worth noting. |
| The selected day lives in the URL (`?date=yyyy-MM-dd`, default: today in Cairo); the schedule is loaded with `switchMap` | Keeping the date in component state; a request counter | The URL is shareable and survives a refresh; `switchMap` cancels the previous request when the room or date changes, so a slow response for an old date can never overwrite the day on screen. | None worth noting. |
| A 404 for the room shows "Room not found" with a link back instead of a Retry button | A generic error with Retry | Retrying a missing room can't help; the user needs a way out. | None worth noting. |
| A live Cairo clock in the header (`Intl.DateTimeFormat` with `timeZone: 'Africa/Cairo'`, ticking every second; the timer is cleared on destroy) | No clock; showing the browser's local time | Users outside Cairo can see at a glance which "now" the booking rules use. | Reads the browser's clock (see Known limitations). |
| Booking form on the same page as the schedule (layout A) | A separate "new booking" page | The user sees what is already booked while choosing a time, and after a 409 the refreshed schedule shows the clash right there. | A longer page on small screens. |
| Times are entered as **Cairo time**, with a warning when the browser's UTC offset differs (e.g. "Your time zone is 1 hour behind office time") | Converting from the user's zone | The office, rooms and API all run on Cairo time; showing one clock avoids "which 10:00?" mistakes. The warning compares offsets at this moment, so a zone with the same offset (Athens in winter) is not warned. | Remote users must think in Cairo time; the warning makes that explicit. |
| Client validators mirror the API's rules and use the **same messages** (`booking-rules.ts`): required, max lengths, end > start, at most 4 hours, start on the hour, whole hours, 08:00–20:00, start not in the past (Cairo now). All messages of a field are shown, not only the first | Only showing server errors | Instant feedback without a round trip; the same wording whether the client or the server catches it. | The rules exist twice (see Known limitations). |
| **Slot picker** instead of time inputs: the booking form shows the day's 1-hour slots as buttons (only 08:00–19:00 starts; slots that have already started are hidden, slots taken by a booking show "Booked" and are disabled). Click a slot to select it, click the slot just before or after to extend (up to 4), click an end slot to shrink, click elsewhere to start over. The room finder has "From" (the same slots) and "For" (1–4 hours, only as many as fit before 20:00) | Native `<input type="time">` with min/max/step; a separate start and duration control in the form too | Nothing outside working hours, in the past, off the grid, over 4 hours or across a booking can be chosen, so most errors can't happen; the booked slots repeat the schedule right where the user picks; the pill shows the result ("10:00–13:00 · 3 h"). | The list of past slots is worked out when the page renders, so a slot that starts while the page is open stays visible until the next change; the server still rejects it with "in the past". |
| After a **409** the form keeps the typed values, shows the server's message in a banner and asks the page to reload the schedule | Clearing the form | The user only needs to change the time; the reloaded schedule shows the conflicting booking. 400 field errors go on the matching inputs and disappear once that input is edited. | None worth noting. |
| The submit button is disabled while the request runs | Debouncing | Prevents double bookings by double clicks (the server's per-room lock is the real guard). | None worth noting. |
| Cancel asks "Cancel this booking? Yes / No" inline, next to the booking | `window.confirm()`; a modal dialog | Clear which booking is affected, keyboard accessible, and easy to test (a native `confirm()` blocks and must be mocked). The buttons are disabled while the request runs; on success, or a 404 because it was already gone, the schedule reloads; other failures show an error. | None worth noting. |
| **Room suggestion:** a floating "Find a room" button (bottom right, on every page) opens a small panel: day, a start slot and 1–4 hours (Cairo time) and number of people. It calls `GET /api/rooms/available`, shows the **best match** (the smallest free room that fits) and the other free rooms. "Book it" opens that room on that day with the **times prefilled** in the booking form (`/rooms/4?date=…&start=09:00&end=11:00`) | A separate search page; picking a room on the client from every room's schedule | Available from anywhere without leaving the current page; the server does the search in one query with the same rules as booking. The same client-side time rules run before the request. | The suggestion is a snapshot; if someone books the room first, the booking form shows the 409 and the refreshed schedule. |
| Route params bound to component inputs (`withComponentInputBinding`) | Reading `ActivatedRoute` in each component | `:id` and `?date=` arrive as signal inputs; less code, easy to test by setting inputs. | Relies on the router feature being enabled in `app.config.ts`. |

### Assumptions

- **Angular 21 instead of the latest major (22):** Angular 22 requires Node 22.22+, while 21 (an LTS release) runs on Node 20.19+, 22.12+ and 24+. Everything the plan asks for (standalone components, signals, `@if`/`@for`) is there.
- **Tests run with Vitest in jsdom, not Karma in ChromeHeadless:** Vitest is what `ng new` sets up in Angular 21 (Karma is deprecated). The command is `npm test -- --watch=false`; it needs no browser.
- **The office is Cairo, for every user.** The day picker, the form and the suggestion all use Cairo time; "today" is today in Cairo.
- **Booked by is free text** (a name or an email); there is no authentication.
- **The schedule reloads after every change** (create, cancel, 409) rather than patching the list locally, so it always matches the server.

### Known limitations

- **The booking rules exist twice**, in `booking-rules.ts` and in the API's validator. The messages are kept identical by hand; if a rule changes on the server, the client must be updated too. The server is always the authority.
- **The "not in the past" check uses the browser's clock**, converted to Cairo time. A wrong laptop clock can let a past time through (the server then rejects it with a 400) or block a valid one.
- **The time zone warning compares offsets at the moment the page loads**; it doesn't update if a daylight saving change happens while the page is open.
- **No authentication:** a booking is protected only by its 4-digit PIN; a forgotten PIN can't be recovered, and old bookings made before PINs can't be cancelled from the app.
- **No optimistic UI:** after booking or cancelling, the list waits for the reload.
- **A room suggestion is a snapshot:** another user can book the room before you; the form then shows the 409.

### What I would improve with more time

- **Share the validation rules** with the backend, e.g. generate the client models and limits from the OpenAPI document, so they can't drift.
- **`GET /api/time`** to sync the clock with the server, so the past check and the header clock don't depend on the laptop's clock.
- Move `toApiError` into an **HTTP interceptor** once there are more endpoints.
- **End-to-end tests with Playwright** against the real API (book, 409, cancel, suggestion), in a real browser.
- **Smarter suggestions:** offer the nearest free time when no room fits, or let the user pick a floor.
- **docker-compose** to run the API and the built frontend with one command.
- i18n (Arabic, right-to-left) and a full accessibility audit (screen reader pass, focus management when the suggestion panel opens).

---

## Project vision

The assessment version is complete. It covers the rooms list, a room's schedule for a day, booking with every rule enforced on the server, no overlaps (even under concurrent requests), cancelling, and the optional "find a free room" extra. This section describes where the product would go next.

Smaller technical improvements are listed in the Backend and Frontend sections above. They are not repeated here.

### Not done in this version

None of these is a booking feature, but a production release would need them first:

| Missing | Why it matters | Planned in |
|---|---|---|
| Docker / `docker-compose` | Run the API and the built frontend with one command, on any machine | Phase 0 |
| A CI pipeline (GitHub Actions running both test suites and the build on each push) | Today the tests only run when someone runs them by hand | Phase 0 |
| End-to-end tests in a real browser (Playwright) | Unit and API tests don't exercise layout or the full click path | Phase 0 |
| Health endpoint, structured logs and metrics | There is no way to see whether the API is up or what it is doing | Phase 0 |
| Accounts | A 4-digit PIN is the only protection, and a forgotten PIN can't be recovered | Phase 1 |

### Roadmap

The phases are ordered by dependency: each one needs the one before it.

| Phase | Theme | Contents | Depends on |
|---|---|---|---|
| **0** | Foundation | PostgreSQL with EF Core migrations, Docker, CI, Playwright, health and logging | — |
| **1** | Who is booking | Accounts and roles (Admin / Booking Manager / User), an audit log, "My bookings", edit and reschedule | Phase 0 (a real database) |
| **2** | The office as data | Working hours and rooms managed in the app, events and days off | Phase 1 (only admins may change them) |
| **3** | Seeing and remembering | A calendar of all bookings, reminder notifications, live updates | Phases 1–2 (who to notify, which days are open) |
| **4** | Insight | Admin dashboards with analytics and logs (Chart.js) | Phases 1–3 (the audit log and data collected since) |
| **5** | Extras | Check-in and auto-release, recurring bookings, room equipment, Outlook / Google Calendar sync, Arabic (RTL) | Each lists its own needs below |

Each feature below follows the same layout: what it is, the decision, the reason for it, and the alternatives that were rejected and why.

### 1. Accounts and roles: Admin, Booking Manager, User

| | **User** | **Booking Manager** | **Admin** |
|---|---|---|---|
| See rooms, schedules and the calendar | Yes | Yes | Yes |
| Book a room | For themselves | For themselves or on behalf of anyone | Same as Booking Manager |
| Edit or cancel a booking | Their own only | Any booking in the rooms they manage | Any booking |
| Add events and days off | No | For the rooms they manage | Office-wide |
| Manage rooms, working hours and rules | No | No | Yes |
| Dashboards and audit log | Their own history | Their rooms | Everything |
| Assign roles | No | No | Yes |

A Booking Manager is someone like a receptionist or an office manager. They run the rooms day to day: book on behalf of visitors, move meetings, and clear no-shows. They cannot change the system itself.

| Decision | Why | Alternatives and why not |
|---|---|---|
| Sign in with the company's identity provider, **OpenID Connect single sign-on** (e.g. Microsoft Entra ID or Google Workspace) | Employees already have company accounts. The app stores no passwords, and leavers lose access automatically. | **Own username and password (ASP.NET Core Identity):** the app would need password storage, resets, lockout and MFA, all of which the company already has. It stays an option for a company without SSO. **Keep the PIN:** it identifies nobody, and a forgotten PIN can't be recovered. |
| Roles come from **groups in the identity provider**, read from the token as claims | Roles are managed where people are already managed. Nobody has to keep a second list in sync. | **A roles table in our database:** this works, but it is one more place to forget to remove someone. It is the fallback if the identity provider has no groups. |
| The API enforces permissions with **policies** (`[Authorize(Policy = "CanManageRoom")]`) plus a check that the booking belongs to the user or to a room they manage. The frontend only hides what the user can't do. | The server is the authority, as it already is for booking rules. Hiding a button is convenience, not security. | **Checks only in the frontend (route guards):** anyone can call the API directly, so this would protect nothing. |
| `BookedBy` becomes a **user id**, and the PIN is removed. An admin can clean up bookings made before accounts. | A booking always belongs to a real person, who can be notified. | **Keep free text next to the account:** two sources of truth for the same thing. |
| Every create, edit and cancel writes an **audit log** row: who, what, when, before and after | Needed to answer "who cancelled my meeting?" and to feed the dashboards. | **Rely on application logs:** logs rotate, are hard to query, and are not meant for users. |

This phase also adds **edit and reschedule** (`PUT /api/bookings/{id}`), which today means cancelling and booking again. It reuses the same validator, and the overlap check excludes the booking being moved. It also adds a **"My bookings" page**.

### 2. More working hours and rooms, managed in the app

| Decision | Why | Alternatives and why not |
|---|---|---|
| Working hours, slot length and the maximum length move from `BookingRules` constants into an **office settings table**, with optional **per-room overrides** (e.g. a training room open 07:00–22:00) | Admins change them from the admin area, with no deploy. Different rooms can keep different hours. | **`appsettings.json`:** still needs a restart or a deploy, and can't differ per room. **Keep the constants:** every change is a code change. |
| The frontend reads the rules from a **`GET /api/settings`** endpoint instead of copying them in `booking-rules.ts` | Removes the duplication listed under known limitations. The slot grid follows the server automatically. | **Generate the rules from OpenAPI at build time:** still needs a rebuild whenever an admin changes the hours. |
| Admins add, edit and **deactivate** rooms (name, floor, capacity, equipment, photo). Rooms are never hard-deleted. | Bookings reference rooms, and past bookings must keep their room for history and analytics. | **Hard delete:** it would delete or orphan the history. |
| When hours shrink, or a room is deactivated, **existing bookings that no longer fit are listed** for the admin to move or cancel, with a notification to the owners. Nothing is cancelled silently. | Changing a rule must not erase meetings people rely on. | **Reject the change while bookings exist:** this blocks legitimate changes. **Auto-cancel them:** surprises users. |

Nothing in the overlap check or the per-room lock changes: they don't depend on the hours.

### 3. Events and days off

| Decision | Why | Alternatives and why not |
|---|---|---|
| A **closure** entity (date range, whole office or specific rooms, reason such as "Eid al-Fitr" or "Maintenance"). The validator rejects bookings in a closure, and the schedule and calendar show it. | Days off become data an admin enters each year. The booking rules stay in one place. | **Hard-code public holidays:** Egyptian holidays follow the Islamic calendar and move every year, and a company also has its own days off. **An external holiday API:** a runtime dependency, and it still can't know company-specific closures. |
| An **event** is a booking type created by a Booking Manager or Admin. It can span several rooms or a whole day (e.g. a town hall in three joined rooms), and it is allowed past the 4-hour limit. | Events need the same overlap protection as bookings, so they reuse the same table, validator and lock, with fewer limits for these roles. | **A separate events table:** it would need its own overlap check against bookings, and two checks can drift. |
| Weekends are part of the **office settings** (e.g. Friday and Saturday off), not closures | They repeat every week. Entering 104 closure rows a year would be wrong. | **Closures for weekends too:** works, but is noisy and easy to forget. |

### 4. Calendar with all the bookings

| Decision | Why | Alternatives and why not |
|---|---|---|
| A **week view** with rooms as rows and days or hours as columns, and a **month view** showing how busy each day is. Both are built as Angular components with CSS grid, reusing the day bar's layout. | Shows the whole office at once. Admins and Booking Managers can spot free rooms and busy days. It fits the existing design and needs no dependency. | **FullCalendar:** good for personal calendars, but its room-by-time "resource timeline" view is a paid premium plugin, and its styling fights the current design. **Angular Material date components:** a date picker, not a calendar of bookings. |
| One endpoint, **`GET /api/bookings?from=&to=&roomId=`**, limited to 31 days per request | The calendar loads a week or a month in one request instead of one request per room per day. | **Reuse the per-room day endpoint:** 5 rooms × 31 days would be 155 requests for a month view. |
| Click a free cell to open the booking form prefilled with the room, day and slot. Users see their own bookings highlighted. | The same flow as the room finder's "Book it", so there is one booking form for everything. | **A separate booking form inside the calendar:** a second form to keep in sync. |

### 5. Reminder notifications

| Decision | Why | Alternatives and why not |
|---|---|---|
| **Email first**: a confirmation when a booking is made, a reminder 15 minutes before it starts, and a notice when someone else edits or cancels your booking | Everyone has email, and it works whether or not the app is open. | **Browser push only:** needs permission, and is lost if the user never opened the app on that device. **SMS:** costs money and needs phone numbers. |
| A **background worker** (.NET `BackgroundService`) checks every minute for reminders due, through a **notifications table** (an outbox) that records what was sent | Sending is retried if the mail server is down, a reminder is never sent twice, and a cancelled booking's reminder is simply not due anymore. | **Send directly when the booking is saved:** a mail server error would fail the booking, and there is nowhere to schedule the 15-minute reminder. **Hangfire or Quartz:** reasonable later, but one periodic query needs no scheduler library. |
| An **`IEmailSender` interface**, with SMTP in development (e.g. a local test inbox) and a provider such as SendGrid or Microsoft Graph in production | Changing the provider is a configuration change, and tests use a fake. | **Call one provider's SDK directly:** locks the code to that provider. |
| Later: **Microsoft Teams / Slack messages** and an **`.ics` invite** attached to the email, so the booking lands in Outlook or Google Calendar | People already live in those tools. | **Our own notification centre only:** users would have to come to the app to see it. |

Live updates belong in this phase too. With **SignalR**, an open schedule refreshes when someone else books, so a user is less likely to hit a 409. The alternative, polling every few seconds, means many requests that mostly return nothing.

### 6. Admin dashboards: analytics and logs (Chart.js)

| Decision | Why | Alternatives and why not |
|---|---|---|
| **Chart.js**, used directly through a small Angular wrapper component of our own (about 30 lines: create the chart in `afterNextRender`, update it from a signal, destroy it on destroy) | It covers every chart needed here (bar, line, doughnut, heatmap through a plugin). It is MIT-licensed, light, and draws on canvas, which stays fast with a year of data. | **ng2-charts:** a wrapper that adds a dependency and lags behind Angular releases, for very little code saved. **D3:** very flexible, but every chart would be built by hand. **ngx-charts:** heavier, SVG-based, and releases slowly. **Power BI or Grafana:** a separate tool and login, and licences. They are good later for management reports, not inside the app. |
| The **server aggregates** (`GET /api/admin/stats?from=&to=` returns ready-made series) | The browser receives a few numbers instead of every booking. The heavy queries run where the indexes are, and the endpoint is protected by the Admin policy. | **Download all bookings and compute in the browser:** slow, and it exposes every booking's details to the page. |
| **What it shows:** occupancy per room and per hour of the day (a heatmap), the busiest days, the average group size compared with room capacity (rooms that are too big or too small), cancellations, no-shows (once check-in exists), and how often the room finder found nothing | These answer the questions an office manager actually has: do we need more rooms, or different-sized ones? | **Raw tables only:** the data is there, but patterns are hard to see. |
| A **log viewer** in the admin area reads the audit log from phase 1, with filters by user, room, action and date, and a CSV export | Answers "who cancelled this?" without database access. | **Give admins access to the server logs:** too technical, and it mixes in system noise. |

### 7. More ideas worth adding

| Idea | Why | Notes |
|---|---|---|
| **Check-in and auto-release:** the booker confirms "I'm here" on a tablet by the door or from their phone; a booking not checked in within 10 minutes is released | A room booked "just in case" is the most common waste in shared offices. This also gives the dashboards a real no-show number. | Needs accounts (phase 1). The release runs in the same background worker as the reminders. |
| **Recurring bookings** (every Monday 10:00) | Weekly meetings are booked once. | Check every occurrence for overlap under one lock and create all or none (described under "How I would extend this"). |
| **Room equipment** (screen, video conferencing, whiteboard) as a filter in the room finder | "Best room" depends on more than capacity. | A many-to-many `RoomFeature` table, managed by admins. |
| **Waiting list:** when the wanted room is taken, ask to be notified if it is cancelled | Turns a 409 into a second chance. | Uses the notification outbox. |
| **Outlook / Google Calendar sync** (two-way, through Microsoft Graph or the Google Calendar API) | Meetings are usually created in a calendar, not in a booking app. | A large feature. Start with the one-way `.ics` invite from phase 3. |
| **Several offices** with their own time zones | Growth beyond Cairo. | Already sketched under "How I would extend this": move the zone and the hours onto an `Office` entity. |
| **Arabic and right-to-left layout** | Many of the office's users would prefer it. | Angular i18n. The CSS would use logical properties (`margin-inline-start`) so the layout mirrors. |

### Principles kept throughout

- **The server stays the authority.** Every new rule (roles, closures, per-room hours) is enforced in the API, and the frontend only mirrors it for a better experience.
- **One booking path.** Bookings, events, recurring meetings and edits all go through the same validator, overlap check and per-room lock, so the rule "no double bookings" can't be bypassed.
- **Nothing is lost silently.** Rooms are deactivated, not deleted; bookings affected by a rule change are listed, not cancelled; every change is in the audit log.
- **A dependency must earn its place.** Chart.js, an identity provider and an email provider do work we shouldn't build ourselves. Small things, like a chart wrapper or a minute-by-minute job, stay in our own code.

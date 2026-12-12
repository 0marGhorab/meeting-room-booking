# Meeting Room Booking

A small web application that lets employees see the office meeting rooms, check a room's bookings for a given day, and book a room without clashing with an existing booking.

| Part | Stack | Folder |
|---|---|---|
| Backend | ASP.NET Core Web API (.NET 8), EF Core, SQLite | [`backend/`](backend/) |
| Frontend | Angular | `frontend/` *(not started yet)* |

---

## Backend

### How to run

**Prerequisites:** [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Nothing else: no database server to install.

```bash
cd backend
dotnet run --project src/RoomBooking.Api
```

- API: `http://localhost:5080`
- Swagger UI (Development only): `http://localhost:5080/swagger`

**Run the tests:**

```bash
cd backend
dotnet test
```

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
│   └── Infrastructure/   Cross-cutting pieces (clock, JSON converters, error handler, locking)
└── tests/RoomBooking.Tests/   xUnit tests
```

### Decisions and tradeoffs

| Decision | Alternatives considered | Why chosen | Tradeoff |
|---|---|---|---|
| Single API project organised by folders, plus one test project | Layered solution (Api / Application / Domain / Infrastructure projects), Clean Architecture | The domain is small (two entities, four endpoints). Folders give the same separation of concerns (thin controllers, services, data access) without the ceremony of extra projects and cross-project wiring. Easier for a reviewer to navigate. | Layer boundaries are enforced by convention, not by project references, so nothing stops a controller from using the `DbContext` directly. If the domain grew, I would split into projects. |
| Plain xUnit `Assert` | FluentAssertions | No extra dependency; FluentAssertions v8+ is under a commercial licence. | Slightly less readable assertion messages. |
| Backend and frontend in sibling folders (`backend/`, `frontend/`) of one repository | Separate repositories, or the .NET solution at the repo root | The assessment asks for both projects in one repository; sibling folders keep each toolchain self-contained. | One extra `cd` in the run instructions. |
| HTTP only on a fixed port (5080) in the launch profile | Default template HTTPS profile with redirection | Runs on a clean machine without trusting a dev certificate; fixed port so the Angular app knows where to call. | Not suitable for production as-is; HTTPS would be terminated by a reverse proxy there. |

### Assumptions

*To be completed as the backend is built.*

### Booking rules

*To be completed.*

### Error contract

*To be completed.*

### Known limitations

*To be completed.*

### What I would improve with more time

*To be completed.*

---

## Frontend

*Not started yet.*

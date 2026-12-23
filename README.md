# Assessment-MedicalCenter
Repo for assessment purposes, small project for a medical center

## Design Notes

### API design

The backend is a .NET 10 ASP.NET Core service exposing a small, resource-oriented REST API. Resources are `Patient` (auth), `Slot` (available time), and `Appointment` (a booking linking a patient to a slot).

Key routes and status codes:

- `POST /api/auth/login` — signs a patient in and issues an auth cookie; returns `200` on success or `401` for bad credentials.
- `POST /api/auth/logout` — clears the session; returns `200`.
- `GET /api/auth/me` — returns the current patient; `401` when unauthenticated.
- `GET /api/slots?specialtyId=&specialistId=&date=&booked=&page=&pageSize=` — searches available slots. `booked` is `all` (every slot), `unbooked`, or `booked` (only the current patient's bookings); `IsBooked` is true only for the current patient's own bookings. Returns `200`.
- `GET /api/slots/specialties` and `GET /api/slots/specialists` — lookup data for the filters; `401` when unauthenticated.
- `POST /api/appointments` — books a slot with a body `{ slotId }`. Returns `201` with the created appointment, or `404` if the slot does not exist and `409` with a `ProblemDetails` body (`application/problem+json`) when the slot is no longer available.
- `DELETE /api/appointments/{id}` — cancels the patient's own appointment; `204` on success, `401` when unauthenticated, `403` for another patient's appointment, `404` if not found. Error responses are `ProblemDetails`.
- `GET /api/appointments/dashboard` — returns the patient's upcoming and cancelled appointments; `401` when unauthenticated.
- `GET /openapi/v1.json` — the generated OpenAPI 3.1.1 document (built from the controllers and DTOs). Cookie-authenticated operations declare a `MedicalCenter.Auth` cookie security scheme.

The status codes follow HTTP semantics deliberately: `201` for a successful creation, `204` for a successful delete with no body, `401` for missing/invalid auth, `403` for a valid auth but forbidden action, and `409` for a conflicting state (slot already booked). Every error response is a `ProblemDetails` document (`application/problem+json`) with `type`, `title`, `status`, and `detail`. Authentication is cookie-based, and `[Authorize]` is applied to every endpoint that requires a signed-in patient.

### Data ownership

The API never trusts the client to say which patient is making a request. The current patient's ID comes from the authenticated cookie's identity claims (`ClaimTypes.NameIdentifier`), read server-side on every request.

- When a patient books a slot, the booking service uses that server-derived ID as the `PatientId` of the new appointment — the client cannot impersonate another patient.
- When a patient cancels, the service loads the appointment and checks that its `PatientId` matches the current patient; otherwise it returns `403`.
- Slot search includes a per-user ownership rule: a slot is shown as "booked" only when the current patient is the one who booked it. Slots booked by other patients are hidden from the list entirely, so a patient never sees or can book someone else's booking. The `IsBooked` flag in responses therefore always means "booked by me", not "booked by anyone".

Together these ensure a patient can only reach, read, or modify their own appointments; ownership is enforced at the server, not the UI.

### Frontend state

Frontend state is split into three buckets:

- **Local (component-level):** transient UI state lives in the slot-search component — the active tab, the current filter form (`searchRequest` and its date input), the loading/error flags, and which slot is being booked. This is UI intent that should not be shared or persisted.
- **Shared (app-level / singletons):** the `AuthService` holds the current patient (loaded from `sessionStorage` on boot and updated on login/logout). It is the single source of truth for "is the user signed in" and drives the auth interceptor and route guards.
- **Server (fetched data):** specialties, specialists, slot results, and the user's appointments come from the API and are stored in component signals (`specialists`, `results`, `upcoming`, `cancelled`). They are never the source of truth; they are refreshed copies of server data.

Keeping the dashboard in sync after a booking or cancellation is done by re-fetching rather than patching local state. After a successful `POST /api/appointments` (book) or `DELETE /api/appointments/{id}` (cancel), the component calls the dashboard endpoint again and replaces the `upcoming`/`cancelled` signals with the fresh server response. This guarantees the lists reflect what the server actually holds — a new booking appears in "Your Appointments" and, on cancellation, the slot reappears as available and the cancellation is added to "Cancelled Appointments" — without a page reload and without risking stale local data diverging from the server.

### Cancellation and rebooking

Cancelling an appointment moves it from the active `Appointments` rows into a `CancelledAppointments` history record, preserving the original appointment ID, booking time, and cancellation time. The slot's `IsBooked` flag is cleared, so the slot reappears in search and can be booked again. The dashboard's cancelled section reads the history table and displays the cancellation time.


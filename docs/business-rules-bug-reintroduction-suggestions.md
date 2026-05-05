# Business Rules Bug Reintroduction Suggestions

This project now enforces appointment business rules correctly in both Razor Pages and API.

If you want to turn this back into a QA bug-hunting exercise later, use this file as a checklist of intentional regressions you can reintroduce in a controlled way.

## Current Correct Rules

- Cannot book in the past.
- Cannot double-book same doctor + date + time slot.
- A patient can have maximum 2 active appointments (today or future).
- Time slots are fixed (`09:00` to `17:00`).
- Cannot cancel past appointments.
- API validation returns proper HTTP status codes (`400` for bad input, `401/403` for auth issues).

## Suggested Future Intentional Bugs

1. **Past-date mismatch (UI vs API)**
   - Keep UI blocking past dates.
   - In API create flow, skip the `date < today` check.
   - Effect: UI passes, API allows invalid records.

2. **Disable max-active enforcement in one layer**
   - Remove max-active check in API service call only.
   - Keep UI check enabled.
   - Effect: Postman can create a 3rd active appointment.

3. **Allow duplicate doctor slot**
   - Remove service duplicate check and/or remove unique DB index on `(DoctorId, Date, TimeSlot)`.
   - Effect: two patients can book same doctor/time.

4. **Wrong delete target**
   - In delete logic, select first appointment for patient instead of requested appointment id.
   - Effect: cancel endpoint removes the wrong row.

5. **Timezone parse issue**
   - Parse date via `DateTime` with forced UTC conversion before mapping to `DateOnly`.
   - Effect: some dates shift by a day.

6. **Inconsistent status codes**
   - Return `200 OK` with `{ succes: false }` for invalid payloads instead of `400`.
   - Effect: QA can report contract inconsistency.

7. **Missing required field validation**
   - Accept empty `TimeSlot` and default to `09:00`.
   - Effect: silent data correction, hidden input errors.

8. **Allow cancel of past appointments via API only**
   - Keep UI guard.
   - Remove past-date cancel check in API path.
   - Effect: inconsistent behavior between web and API.

## Safe Toggle Strategy

If you want to enable/disable intentional bugs quickly:

- Add a config flag section in `appsettings.Development.json`, e.g. `QaBugs`.
- Branch service checks based on those flags.
- Keep defaults `false` so normal behavior remains correct.

Example flags:

- `QaBugs.AllowPastBookingApi`
- `QaBugs.SkipMaxActiveRuleApi`
- `QaBugs.AllowDuplicateDoctorSlot`
- `QaBugs.DeleteWrongAppointmentApi`
- `QaBugs.Return200OnValidationErrors`


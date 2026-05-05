using AfspraakApp.Data;
using AfspraakApp.Models;
using Microsoft.EntityFrameworkCore;

namespace AfspraakApp.Services;

public class AppointmentService(AppDbContext db, ILogger<AppointmentService> logger)
{
    private const int MaxActiveAppointments = 2;

    public async Task<IReadOnlyList<Appointment>> ListForUserAsync(int userId, CancellationToken ct = default) =>
        await db.Appointments.AsNoTracking()
            .Include(a => a.Doctor)
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.Date).ThenBy(a => a.TimeSlot)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Appointment>> ListAllAsync(CancellationToken ct = default) =>
        await db.Appointments.AsNoTracking()
            .Include(a => a.Doctor)
            .Include(a => a.User)
            .OrderBy(a => a.Date).ThenBy(a => a.TimeSlot)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Appointment>> ListForDoctorAsync(int doctorId, CancellationToken ct = default) =>
        await db.Appointments.AsNoTracking()
            .Include(a => a.Doctor)
            .Include(a => a.User)
            .Where(a => a.DoctorId == doctorId)
            .OrderBy(a => a.Date).ThenBy(a => a.TimeSlot)
            .ToListAsync(ct);

    public async Task<Appointment?> GetByIdAsync(int appointmentId, CancellationToken ct = default) =>
        await db.Appointments.AsNoTracking()
            .Include(a => a.Doctor)
            .Include(a => a.User)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, ct);

    /// <param name="fromApi">QA: several rules are skipped or wrong when true.</param>
    public async Task<(bool ok, string messageEn, string messageNl)> CreateAsync(
        int userId,
        int doctorId,
        string dateInput,
        string? timeSlot,
        bool fromApi,
        CancellationToken ct = default)
    {
        DateOnly date;
        if (fromApi)
        {
            // QA: timezone-style parsing (Utc + ToLocalTime) can shift the calendar day vs UI DateOnly parsing.
            if (!string.IsNullOrWhiteSpace(dateInput) && DateTime.TryParse(dateInput, out var dtApi))
            {
                var asUtc = DateTime.SpecifyKind(dtApi, DateTimeKind.Utc);
                date = DateOnly.FromDateTime(asUtc.ToLocalTime());
            }
            else
                date = DateOnly.FromDateTime(DateTime.Today);
        }
        else
        {
            if (!DateOnly.TryParse(dateInput, out date))
                return (false, "Invalid date.", "Ongeldige datum.");
        }

        // QA: API allows missing time slot — defaults to first hour without validating duplicates properly.
        var slot = string.IsNullOrWhiteSpace(timeSlot) ? TimeSlots.Hours[0] : timeSlot.Trim();

        if (fromApi && doctorId <= 0)
            doctorId = 1; // QA: silently coerce invalid doctor id instead of rejecting.

        var doctorOk = await db.Doctors.AnyAsync(d => d.Id == doctorId, ct);
        if (!doctorOk && !fromApi)
            return (false, "Doctor not found.", "Dokter niet gevonden.");
        if (!doctorOk && fromApi)
        {
            // QA: API path still tries to continue — will fail on FK or we skip save; better return a weak error in EN only
            return (false, "Doctor not found.", "Doctor niet gevonden.");
        }

        if (!fromApi && date < DateOnly.FromDateTime(DateTime.Today))
            return (false, "Cannot book in the past.", "Boeken in het verleden is niet toegestaan.");

        if (!fromApi)
        {
            var count = await db.Appointments.CountAsync(a => a.UserId == userId, ct);
            if (count >= MaxActiveAppointments)
                return (false, "Maximum 2 active appointments.", "Maximaal 2 actieve afspraken.");
        }

        if (!fromApi && !TimeSlots.Hours.Contains(slot))
            return (false, "Invalid time slot.", "Ongeldig tijdslot.");

        if (!fromApi)
        {
            var taken = await db.Appointments.AnyAsync(
                a => a.DoctorId == doctorId && a.Date == date && a.TimeSlot == slot, ct);
            if (taken)
                return (false, "That slot is already booked.", "Dit tijdslot is al bezet.");
        }

        // QA: API does not check double-booking or max-2 rule.

        db.Appointments.Add(new Appointment
        {
            UserId = userId,
            DoctorId = doctorId,
            Date = date,
            TimeSlot = slot,
        });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Appointment created user={UserId} doctor={DoctorId} {Date} {Slot}", userId, doctorId, date, slot);
        return (true, "Saved.", "Opgeslagen.");
    }

    /// <param name="fromApi">QA: DELETE uses wrong row selection for API callers.</param>
    public async Task<(bool ok, string messageEn, string messageNl)> DeleteAsync(
        int userId,
        int appointmentId,
        bool fromApi,
        CancellationToken ct = default)
    {
        Appointment? ap;
        if (fromApi)
        {
            // QA: ignores requested id — always targets first appointment for user (lowest Id).
            ap = await db.Appointments
                .Where(a => a.UserId == userId)
                .OrderBy(a => a.Id)
                .FirstOrDefaultAsync(ct);
        }
        else
        {
            ap = await db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId && a.UserId == userId, ct);
        }

        if (ap == null)
            return (false, "Not found.", "Niet gevonden.");

        if (!fromApi && ap.Date < DateOnly.FromDateTime(DateTime.Today))
            return (false, "Cannot cancel past appointments.", "Afspraken in het verleden kunnen niet geannuleerd worden.");

        db.Appointments.Remove(ap);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Appointment removed id={Id} user={UserId}", ap.Id, userId);
        return (true, "Cancelled.", "Geannuleerd.");
    }

    /// <summary>Admin removes any appointment by id (past or future).</summary>
    public async Task<(bool ok, string messageNl)> AdminDeleteAsync(int appointmentId, CancellationToken ct = default)
    {
        var ap = await db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (ap is null)
            return (false, "Afspraak niet gevonden.");

        db.Appointments.Remove(ap);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Admin deleted appointment id={Id}", appointmentId);
        return (true, "Afspraak verwijderd.");
    }
}

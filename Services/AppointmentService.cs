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

    public async Task<(bool ok, string messageEn, string messageNl)> CreateAsync(
        int userId,
        int doctorId,
        string dateInput,
        string? timeSlot,
        bool fromApi,
        CancellationToken ct = default)
    {
        if (!DateOnly.TryParse(dateInput, out var date))
            return (false, "Invalid date.", "Ongeldige datum.");

        var slot = (timeSlot ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(slot))
            return (false, "Time slot is required.", "Tijdslot is verplicht.");

        var doctorOk = await db.Doctors.AnyAsync(d => d.Id == doctorId, ct);
        if (!doctorOk)
            return (false, "Doctor not found.", "Dokter niet gevonden.");

        if (date < DateOnly.FromDateTime(DateTime.Today))
            return (false, "Cannot book in the past.", "Boeken in het verleden is niet toegestaan.");

        var activeCount = await db.Appointments
            .CountAsync(a => a.UserId == userId && a.Date >= DateOnly.FromDateTime(DateTime.Today), ct);
        if (activeCount >= MaxActiveAppointments)
            return (false, "Maximum 2 active appointments.", "Maximaal 2 actieve afspraken.");

        if (!TimeSlots.Hours.Contains(slot))
            return (false, "Invalid time slot.", "Ongeldig tijdslot.");

        var taken = await db.Appointments.AnyAsync(
            a => a.DoctorId == doctorId && a.Date == date && a.TimeSlot == slot, ct);
        if (taken)
            return (false, "That slot is already booked.", "Dit tijdslot is al bezet.");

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

    public async Task<(bool ok, string messageEn, string messageNl)> DeleteAsync(
        int userId,
        int appointmentId,
        bool fromApi,
        CancellationToken ct = default)
    {
        var ap = await db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId && a.UserId == userId, ct);

        if (ap == null)
            return (false, "Not found.", "Niet gevonden.");

        if (ap.Date < DateOnly.FromDateTime(DateTime.Today))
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

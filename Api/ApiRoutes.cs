using AfspraakApp.Data;
using AfspraakApp.Models;
using AfspraakApp.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace AfspraakApp.Api;

public static class ApiRoutes
{
    public static void MapDutchApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        var beheerApi = api.MapGroup("").RequireAuthorization("AdminOnly");

        api.MapPost("/authenticatie/registreren", async (
            RegisterApiRequest body,
            AuthService auth,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Email))
                return Results.BadRequest(new { succes = false, fout = "E-mail is verplicht." });

            if (body.Email!.Length < 3 || !body.Email.Contains('@', StringComparison.Ordinal))
                return Results.BadRequest(new { succes = false, fout = "Ongeldig e-mailadres." });

            if (body.Password is null)
                return Results.BadRequest(new { succes = false, fout = "Wachtwoord is verplicht." });

            if (body.Password.Length < 6)
                return Results.BadRequest(new { succes = false, fout = "Wachtwoord te kort." });

            var role = string.IsNullOrWhiteSpace(body.Role) ? Roles.Patient : body.Role.Trim();
            if (string.Equals(role, "User", StringComparison.OrdinalIgnoreCase))
                role = Roles.Patient;
            var (ok, en, nl) = await auth.RegisterAsync(body.Email, body.Password, role, body.Specialty, ct);
            if (!ok)
                return Results.BadRequest(new { succes = false, fout = nl, detail = en });

            return Results.Ok(new { succes = true, bericht = nl });
        }).WithTags("Authenticatie");

        api.MapPost("/authenticatie/login", async (
            HttpContext http,
            LoginApiRequest body,
            AuthService auth,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Email) || body.Password is null)
                return Results.Unauthorized();

            var user = await auth.ValidateLoginAsync(body.Email, body.Password, ct);
            if (user == null)
                return Results.Json(new { fout = "Onjuiste inloggegevens." }, statusCode: StatusCodes.Status401Unauthorized);

            await http.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                AuthService.CreatePrincipal(user));

            return Results.Ok(new { succes = true, bericht = "Ingelogd." });
        }).WithTags("Authenticatie");

        // --- Doctors (read, admin in Swagger flow) ---
        beheerApi.MapGet("/dokters", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.Doctors.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct);
            return Results.Ok(list.Select(d => new { d.Id, naam = d.Name, specialiteit = d.Specialty }));
        }).WithTags("Dokters");

        beheerApi.MapGet("/dokters/{dokterId:int}", async (AppDbContext db, int dokterId, CancellationToken ct) =>
        {
            var d = await db.Doctors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dokterId, ct);
            return d is null ? Results.NotFound(new { fout = "Dokter niet gevonden." }) : Results.Ok(new { d.Id, naam = d.Name, specialiteit = d.Specialty });
        }).WithTags("Dokters");

        async Task<IResult> AppointmentsForDoctor(AppointmentService svc, int dokterId, CancellationToken ct)
        {
            var items = await svc.ListForDoctorAsync(dokterId, ct);
            return Results.Ok(items.Select(ProjectAppointment));
        }

        beheerApi.MapGet("/dokters/{dokterId:int}/afspraken", AppointmentsForDoctor)
            .WithTags("Dokters", "Afspraken");

        beheerApi.MapGet("/afspraken/dokter/{dokterId:int}", AppointmentsForDoctor)
            .WithTags("Afspraken");

        // --- Appointments (read, admin) ---
        beheerApi.MapGet("/afspraken/alles", async (
            AppointmentService svc,
            CancellationToken ct) =>
        {
            var items = await svc.ListAllAsync(ct);
            return Results.Ok(items.Select(ProjectAppointment));
        }).WithTags("Afspraken");

        beheerApi.MapGet("/afspraken", async (
            AppointmentService svc,
            CancellationToken ct) =>
        {
            var items = await svc.ListAllAsync(ct);
            return Results.Ok(items.Select(ProjectAppointment));
        }).WithTags("Afspraken");

        beheerApi.MapGet("/afspraken/patient/{patientId:int}", async (
            AppointmentService svc,
            int patientId,
            CancellationToken ct) =>
        {
            var items = await svc.ListForUserAsync(patientId, ct);
            return Results.Ok(items.Select(ProjectAppointment));
        }).WithTags("Afspraken");

        beheerApi.MapGet("/afspraken/een/{afspraakId:int}", async (
            AppointmentService svc,
            int afspraakId,
            CancellationToken ct) =>
        {
            var ap = await svc.GetByIdAsync(afspraakId, ct);
            if (ap is null)
                return Results.NotFound(new { fout = "Afspraak niet gevonden." });

            return Results.Ok(ProjectAppointment(ap));
        }).WithTags("Afspraken");

        // --- Patients (read, admin): accounts with role Patient only ---
        beheerApi.MapGet("/patienten", async (AppDbContext db, CancellationToken ct) =>
        {
            var patients = await db.Users.AsNoTracking()
                .Where(u => u.Role == Roles.Patient)
                .OrderBy(u => u.Email)
                .ToListAsync(ct);
            return Results.Ok(patients.Select(p => new { p.Id, p.Email }));
        }).WithTags("Patienten");

        // --- Mutations (admin in Swagger flow, explicit ids in request) ---
        beheerApi.MapPost("/afspraken", async (
            AppointmentCreateApiRequest body,
            AppointmentService svc,
            CancellationToken ct) =>
        {
            if (body.PatientId <= 0)
                return Results.BadRequest(new { succes = false, fout = "Ongeldige patientId." });
            if (body.DoctorId <= 0)
                return Results.BadRequest(new { succes = false, fout = "Ongeldige dokterId." });
            if (string.IsNullOrWhiteSpace(body.Date))
                return Results.BadRequest(new { succes = false, fout = "Datum is verplicht." });
            if (string.IsNullOrWhiteSpace(body.TimeSlot))
                return Results.BadRequest(new { succes = false, fout = "Tijdslot is verplicht." });

            var (ok, en, nl) = await svc.CreateAsync(body.PatientId, body.DoctorId, body.Date ?? "", body.TimeSlot, fromApi: true, ct);
            if (!ok)
                return Results.BadRequest(new { succes = false, fout = nl, detail = en });

            return Results.Created("/api/afspraken", new { succes = true, bericht = nl });
        }).WithTags("Afspraken");

        beheerApi.MapDelete("/afspraken/{id:int}/patient/{patientId:int}", async (
            int id,
            int patientId,
            AppointmentService svc,
            CancellationToken ct) =>
        {
            var (ok, en, nl) = await svc.DeleteAsync(patientId, id, fromApi: true, ct);
            if (!ok)
                return Results.BadRequest(new { succes = false, message = en, fout = nl });

            return Results.Ok(new { succes = true, bericht = nl });
        }).WithTags("Afspraken");
    }

    private static object ProjectAppointment(Appointment a) => new
    {
        a.Id,
        patientId = a.UserId,
        patientEmail = a.User?.Email,
        dokterId = a.DoctorId,
        dokterNaam = a.Doctor?.Name,
        a.Date,
        tijdslot = a.TimeSlot,
    };

}

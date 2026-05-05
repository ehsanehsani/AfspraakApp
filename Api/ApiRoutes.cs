using System.Security.Claims;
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

        api.MapPost("/authenticatie/registreren", async (
            RegisterApiRequest body,
            AuthService auth,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Email))
            {
                // QA: returns 200 OK instead of 400 for invalid input.
                return Results.Ok(new { succes = false, fout = "Email is required." });
            }

            if (body.Email!.Length < 3 || !body.Email.Contains('@', StringComparison.Ordinal))
            {
                return Results.Ok(new { succes = false, fout = "Invalid email." });
            }

            // QA: empty password slips through with generic 200 response (no proper validation message in Dutch).
            if (body.Password is null)
                return Results.Ok(new { success = false, error = "Password required." });

            if (body.Password.Length < 6)
                return Results.BadRequest(new { fout = "Wachtwoord te kort." });

            var role = string.IsNullOrWhiteSpace(body.Role) ? Roles.Patient : body.Role.Trim();
            if (string.Equals(role, "User", StringComparison.OrdinalIgnoreCase))
                role = Roles.Patient;
            var (ok, en, nl) = await auth.RegisterAsync(body.Email, body.Password, role, body.Specialty, ct);
            if (!ok)
                return Results.Ok(new { succes = false, fout = nl, detail = en });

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

        // --- Doctors (read) ---
        api.MapGet("/dokters", async (AppDbContext db, CancellationToken ct) =>
        {
            var list = await db.Doctors.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct);
            return Results.Ok(list.Select(d => new { d.Id, naam = d.Name, specialiteit = d.Specialty }));
        }).WithTags("Dokters").AllowAnonymous();

        api.MapGet("/dokters/{dokterId:int}", async (AppDbContext db, int dokterId, CancellationToken ct) =>
        {
            var d = await db.Doctors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dokterId, ct);
            return d is null ? Results.NotFound(new { fout = "Dokter niet gevonden." }) : Results.Ok(new { d.Id, naam = d.Name, specialiteit = d.Specialty });
        }).WithTags("Dokters").AllowAnonymous();

        async Task<IResult> AppointmentsForDoctor(AppointmentService svc, int dokterId, CancellationToken ct)
        {
            var items = await svc.ListForDoctorAsync(dokterId, ct);
            return Results.Ok(items.Select(ProjectAppointment));
        }

        api.MapGet("/dokters/{dokterId:int}/afspraken", AppointmentsForDoctor)
            .WithTags("Dokters", "Afspraken").AllowAnonymous();

        api.MapGet("/afspraken/dokter/{dokterId:int}", AppointmentsForDoctor)
            .WithTags("Afspraken").AllowAnonymous();

        // --- Appointments (read, overview) ---
        api.MapGet("/afspraken/alles", async (
            AppointmentService svc,
            CancellationToken ct) =>
        {
            var items = await svc.ListAllAsync(ct);
            return Results.Ok(items.Select(ProjectAppointment));
        }).WithTags("Afspraken").RequireAuthorization("AdminOnly");

        api.MapGet("/afspraken/patient/{patientId:int}", async (
            ClaimsPrincipal user,
            AppointmentService svc,
            int patientId,
            CancellationToken ct) =>
        {
            var callerId = GetUserId(user);
            if (callerId is null)
                return Results.Unauthorized();

            if (!IsAdmin(user) && callerId.Value != patientId)
                return Results.Json(new { fout = "Alleen eigen patient-ID of admin." }, statusCode: StatusCodes.Status403Forbidden);

            var items = await svc.ListForUserAsync(patientId, ct);
            return Results.Ok(items.Select(ProjectAppointment));
        }).WithTags("Afspraken").RequireAuthorization();

        api.MapGet("/afspraken/een/{afspraakId:int}", async (
            ClaimsPrincipal user,
            AppointmentService svc,
            int afspraakId,
            CancellationToken ct) =>
        {
            var callerId = GetUserId(user);
            if (callerId is null)
                return Results.Unauthorized();

            var ap = await svc.GetByIdAsync(afspraakId, ct);
            if (ap is null)
                return Results.NotFound(new { fout = "Afspraak niet gevonden." });

            if (!IsAdmin(user) && ap.UserId != callerId.Value)
                return Results.Json(new { fout = "Geen toegang tot deze afspraak." }, statusCode: StatusCodes.Status403Forbidden);

            return Results.Ok(ProjectAppointment(ap));
        }).WithTags("Afspraken").RequireAuthorization();

        // --- Patients (read, admin): accounts with role Patient only ---
        api.MapGet("/patienten", async (AppDbContext db, CancellationToken ct) =>
        {
            var patients = await db.Users.AsNoTracking()
                .Where(u => u.Role == Roles.Patient)
                .OrderBy(u => u.Email)
                .ToListAsync(ct);
            return Results.Ok(patients.Select(p => new { p.Id, p.Email }));
        }).WithTags("Patienten").RequireAuthorization("AdminOnly");

        // --- Authenticated: own list (patients/doctors) or all appointments (admin) + mutations ---
        api.MapGet("/afspraken", async (
            ClaimsPrincipal user,
            AppointmentService svc,
            CancellationToken ct) =>
        {
            var id = GetUserId(user);
            if (id is null) return Results.Unauthorized();

            // Admin: same dataset as /afspraken/alles — handy default in Swagger after admin login.
            var items = IsAdmin(user)
                ? await svc.ListAllAsync(ct)
                : await svc.ListForUserAsync(id.Value, ct);

            return Results.Ok(items.Select(ProjectAppointment));
        }).RequireAuthorization().WithTags("Afspraken");

        api.MapPost("/afspraken", async (
            ClaimsPrincipal user,
            AppointmentCreateApiRequest body,
            AppointmentService svc,
            CancellationToken ct) =>
        {
            var id = GetUserId(user);
            if (id is null) return Results.Unauthorized();

            if (IsAdmin(user))
            {
                return Results.Json(
                    new { fout = "Admin kan geen afspraken boeken; alleen bekijken en beheren." },
                    statusCode: StatusCodes.Status403Forbidden);
            }

            var (ok, en, nl) = await svc.CreateAsync(id.Value, body.DoctorId, body.Date ?? "", body.TimeSlot, fromApi: true, ct);
            if (!ok)
                return Results.Ok(new { succes = false, fout = en });

            return Results.Ok(new { succes = true, bericht = nl });
        }).RequireAuthorization().WithTags("Afspraken");

        api.MapDelete("/afspraken/{id:int}", async (
            ClaimsPrincipal user,
            int id,
            AppointmentService svc,
            CancellationToken ct) =>
        {
            var userId = GetUserId(user);
            if (userId is null) return Results.Unauthorized();

            var (ok, en, nl) = await svc.DeleteAsync(userId.Value, id, fromApi: true, ct);
            if (!ok)
                return Results.Ok(new { succes = false, message = en, fout = nl });

            return Results.Ok(new { succes = true, bericht = nl, note = "Cancelled entry (see server logs for actual id)." });
        }).RequireAuthorization().WithTags("Afspraken");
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

    private static int? GetUserId(ClaimsPrincipal p) =>
        int.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static bool IsAdmin(ClaimsPrincipal p) => p.IsInRole(Roles.Admin);
}

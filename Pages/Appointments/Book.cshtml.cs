using System.ComponentModel.DataAnnotations;
using AfspraakApp.Data;
using AfspraakApp.Models;
using AfspraakApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AfspraakApp.Pages.Appointments;

[Authorize(Roles = $"{Roles.Patient},{Roles.Doctor}")]
public class BookModel(AppDbContext db, AppointmentService appointments) : PageModel
{
    public SelectList DoctorSelect { get; set; } = null!;
    public SelectList TimeSelect { get; set; } = null!;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Kies een dokter.")]
        public int DoctorId { get; set; }

        [Required(ErrorMessage = "Kies een datum.")]
        [DataType(DataType.Date)]
        public DateTime Date { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Kies een tijdslot.")]
        public string TimeSlot { get; set; } = TimeSlots.Hours[0];
    }

    public async Task OnGetAsync(CancellationToken ct)
    {
        await LoadLookupsAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        await LoadLookupsAsync(ct);

        var dateOnly = DateOnly.FromDateTime(Input.Date.Date);
        if (dateOnly < DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(Input.Date), "Datum mag niet in het verleden liggen.");

        if (!ModelState.IsValid)
            return Page();

        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        var (ok, _, nl) = await appointments.CreateAsync(
            userId,
            Input.DoctorId,
            dateOnly.ToString("yyyy-MM-dd"),
            Input.TimeSlot,
            fromApi: false,
            ct);

        if (!ok)
        {
            ModelState.AddModelError(string.Empty, nl);
            return Page();
        }

        return RedirectToPage("/Appointments/Mine");
    }

    private async Task LoadLookupsAsync(CancellationToken ct)
    {
        var doctors = await db.Doctors.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct);
        DoctorSelect = new SelectList(doctors, "Id", "Name");
        TimeSelect = new SelectList(TimeSlots.Hours);
    }
}

using AfspraakApp.Models;
using AfspraakApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AfspraakApp.Pages.Appointments;

[Authorize(Roles = $"{Roles.Patient},{Roles.Doctor}")]
public class MineModel(AppointmentService appointments) : PageModel
{
    public IReadOnlyList<Appointment> Items { get; private set; } = Array.Empty<Appointment>();

    public async Task OnGetAsync(CancellationToken ct)
    {
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        Items = await appointments.ListForUserAsync(userId, ct);
    }

    public async Task<IActionResult> OnPostCancelAsync(int id, CancellationToken ct)
    {
        var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
        var (ok, _, nl) = await appointments.DeleteAsync(userId, id, fromApi: false, ct);
        if (!ok)
            TempData["Error"] = nl;
        return RedirectToPage();
    }
}

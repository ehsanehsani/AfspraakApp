using AfspraakApp.Models;
using AfspraakApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AfspraakApp.Pages.Admin.Appointments;

[Authorize(Roles = Roles.Admin)]
public class IndexModel(AppointmentService appointments) : PageModel
{
    public IReadOnlyList<Appointment> Items { get; private set; } = Array.Empty<Appointment>();

    public async Task OnGetAsync(CancellationToken ct) =>
        Items = await appointments.ListAllAsync(ct);

    public async Task<IActionResult> OnPostRemoveAsync(int id, CancellationToken ct)
    {
        var (ok, nl) = await appointments.AdminDeleteAsync(id, ct);
        if (!ok)
            TempData["Error"] = nl;
        else
            TempData["Message"] = nl;
        return RedirectToPage();
    }
}

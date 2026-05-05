using AfspraakApp.Data;
using AfspraakApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AfspraakApp.Pages.Admin.Doctors;

[Authorize(Roles = Roles.Admin)]
public class IndexModel(AppDbContext db) : PageModel
{
    public IList<Doctor> Doctors { get; private set; } = new List<Doctor>();

    public async Task OnGetAsync(CancellationToken ct) =>
        Doctors = await db.Doctors.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct);

    public async Task<IActionResult> OnPostUpdateAsync(int id, string name, string specialty, CancellationToken ct)
    {
        var doctor = await db.Doctors.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (doctor == null)
            return NotFound();

        doctor.Name = name.Trim();
        doctor.Specialty = specialty.Trim();
        await db.SaveChangesAsync(ct);
        return RedirectToPage();
    }
}

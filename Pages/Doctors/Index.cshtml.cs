using AfspraakApp.Data;
using AfspraakApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AfspraakApp.Pages.Doctors;

[Authorize]
public class IndexModel(AppDbContext db) : PageModel
{
    public IList<Doctor> Doctors { get; private set; } = new List<Doctor>();

    public async Task OnGetAsync(CancellationToken ct) =>
        Doctors = await db.Doctors.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct);
}

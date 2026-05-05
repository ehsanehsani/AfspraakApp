using AfspraakApp.Data;
using AfspraakApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AfspraakApp.Pages.Admin.Users;

[Authorize(Roles = Roles.Admin)]
public class IndexModel(AppDbContext db) : PageModel
{
    public IList<User> Users { get; private set; } = new List<User>();

    public async Task OnGetAsync(CancellationToken ct) =>
        Users = await db.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync(ct);

    public async Task<IActionResult> OnPostUpdateAsync(int id, string email, string role, string? specialty, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user == null)
            return NotFound();

        email = email.Trim();
        if (await db.Users.AnyAsync(u => u.Email == email && u.Id != id, ct))
        {
            ModelState.AddModelError(string.Empty, "E-mail is al in gebruik.");
            Users = await db.Users.AsNoTracking().OrderBy(u => u.Email).ToListAsync(ct);
            return Page();
        }

        user.Email = email;
        user.Role = role.Trim();
        user.Specialty = role == Roles.Doctor ? specialty?.Trim() : null;
        await db.SaveChangesAsync(ct);
        return RedirectToPage();
    }
}

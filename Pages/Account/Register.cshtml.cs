using System.ComponentModel.DataAnnotations;
using AfspraakApp.Models;
using AfspraakApp.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace AfspraakApp.Pages.Account;

public class RegisterModel(AuthService auth) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public SelectList RoleOptions { get; } = new(new[]
    {
        new { Value = Roles.Patient, Text = "Patient" },
        new { Value = Roles.Doctor, Text = "Arts" },
    }, "Value", "Text");

    public SelectList SpecialtyOptions { get; } = new(Specialties.Options);

    public class InputModel
    {
        [Required(ErrorMessage = "E-mail is verplicht.")]
        [EmailAddress(ErrorMessage = "Ongeldig e-mailadres.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Wachtwoord is verplicht.")]
        [StringLength(200, MinimumLength = 6, ErrorMessage = "Wachtwoord moet minimaal 6 tekens zijn.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Rol is verplicht.")]
        public string Role { get; set; } = Roles.Patient;

        public string? Specialty { get; set; }
    }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Input.Role != Roles.Doctor)
            Input.Specialty = null;

        if (Input.Role == Roles.Doctor && string.IsNullOrWhiteSpace(Input.Specialty))
            ModelState.AddModelError(nameof(Input.Specialty), "Kies een specialiteit voor een arts.");

        if (!ModelState.IsValid)
            return Page();

        var (ok, _, nl) = await auth.RegisterAsync(Input.Email, Input.Password, Input.Role, Input.Specialty);
        if (!ok)
        {
            ModelState.AddModelError(string.Empty, nl);
            return Page();
        }

        return RedirectToPage("/Account/Login");
    }
}

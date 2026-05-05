using System.Security.Claims;
using AfspraakApp.Data;
using AfspraakApp.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AfspraakApp.Services;

public class AuthService(
    AppDbContext db,
    IPasswordHasher<User> passwordHasher,
    ILogger<AuthService> logger)
{
    public async Task<(bool success, string messageEn, string messageNl)> RegisterAsync(
        string email,
        string password,
        string role,
        string? specialty,
        CancellationToken ct = default)
    {
        email = email.Trim();
        if (string.IsNullOrEmpty(email) || !email.Contains('@', StringComparison.Ordinal))
            return (false, "Invalid email address.", "Ongeldig e-mailadres.");

        if (password.Length < 6)
            return (false, "Password must be at least 6 characters.", "Wachtwoord moet minimaal 6 tekens zijn.");

        if (string.Equals(role, "User", StringComparison.OrdinalIgnoreCase))
            role = Roles.Patient;

        if (role == Roles.Doctor && string.IsNullOrWhiteSpace(specialty))
            return (false, "Specialty is required for doctors.", "Specialiteit is verplicht voor artsen.");

        if (role != Roles.Patient && role != Roles.Doctor && role != Roles.Admin)
            role = Roles.Patient;

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            return (false, "Email already registered.", "Dit e-mailadres is al geregistreerd.");

        var user = new User
        {
            Email = email,
            Role = role,
            Specialty = role == Roles.Doctor ? specialty?.Trim() : null,
            PasswordHash = passwordHasher.HashPassword(new User(), password),
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User registered: {Email}", email);
        return (true, "Registered.", "Registratie gelukt.");
    }

    public async Task<User?> ValidateLoginAsync(string email, string password, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email.Trim(), ct);
        if (user == null) return null;
        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed) return null;
        return user;
    }

    public static ClaimsPrincipal CreatePrincipal(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Email),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }
}

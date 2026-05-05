using AfspraakApp.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AfspraakApp.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(AppDbContext db, IConfiguration config, ILogger logger, CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);

        if (await db.Doctors.AnyAsync(ct))
            return;

        var adminEmail = config["Seed:AdminEmail"] ?? "admin@afspraakapp.local";
        var adminPassword = config["Seed:AdminPassword"] ?? "Admin123!";
        var hasher = new PasswordHasher<User>();

        var admin = new User
        {
            Email = adminEmail,
            Role = Roles.Admin,
            Specialty = null,
            PasswordHash = hasher.HashPassword(new User(), adminPassword),
        };
        db.Users.Add(admin);

        db.Doctors.AddRange(
            new Doctor { Name = "Dr. Anna de Vries", Specialty = "Huisarts" },
            new Doctor { Name = "Dr. Bas Jansen", Specialty = "Cardioloog" },
            new Doctor { Name = "Dr. Chaima El Idrissi", Specialty = "Dermatoloog" });

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded database with admin and doctors.");
    }
}

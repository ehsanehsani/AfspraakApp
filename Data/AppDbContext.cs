using AfspraakApp.Models;
using Microsoft.EntityFrameworkCore;

namespace AfspraakApp.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.PasswordHash).HasMaxLength(500);
            e.Property(x => x.Role).HasMaxLength(32);
            e.Property(x => x.Specialty).HasMaxLength(128);
        });

        modelBuilder.Entity<Doctor>(e =>
        {
            e.ToTable("Doctors");
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Specialty).HasMaxLength(128);
        });

        modelBuilder.Entity<Appointment>(e =>
        {
            e.ToTable("Appointments");
            e.Property(x => x.TimeSlot).HasMaxLength(8);
            e.HasIndex(x => new { x.DoctorId, x.Date, x.TimeSlot }).IsUnique();
            e.HasOne(x => x.Doctor).WithMany(d => d.Appointments).HasForeignKey(x => x.DoctorId);
            e.HasOne(x => x.User).WithMany(u => u.Appointments).HasForeignKey(x => x.UserId);
        });
    }
}

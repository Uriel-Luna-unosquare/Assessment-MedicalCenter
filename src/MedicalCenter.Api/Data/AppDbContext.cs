using Microsoft.EntityFrameworkCore;
using MedicalCenter.Api.Entities;

namespace MedicalCenter.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<Specialist> Specialists => Set<Specialist>();
    public DbSet<Slot> Slots => Set<Slot>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<CancelledAppointment> CancelledAppointments => Set<CancelledAppointment>();
    public DbSet<Patient> Patients => Set<Patient>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Specialty>(e =>
        {
            e.HasIndex(s => s.Name).IsUnique();
            e.Property(s => s.Name).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<Specialist>(e =>
        {
            e.Property(s => s.Name).HasMaxLength(100).IsRequired();
            e.Property(s => s.Shift).HasMaxLength(20).IsRequired();
            e.Property(s => s.WorkingDays).HasMaxLength(50).IsRequired();
            e.HasOne(s => s.Specialty).WithMany(s => s.Specialists).HasForeignKey(s => s.SpecialtyId);
        });

        modelBuilder.Entity<Slot>(e =>
        {
            e.Property(s => s.StartUtc).IsRequired();
            e.HasIndex(s => new { s.StartUtc, s.SpecialistId });
            e.HasIndex(s => s.StartUtc).HasFilter("\"IsBooked\" = 0");
            e.HasOne(s => s.Specialist).WithMany(s => s.Slots).HasForeignKey(s => s.SpecialistId);
        });

        modelBuilder.Entity<Appointment>(e =>
        {
            e.HasOne(a => a.Slot).WithOne(s => s.Appointment).HasForeignKey<Appointment>(a => a.SlotId);
            e.HasOne(a => a.Patient).WithMany(p => p.Appointments).HasForeignKey(a => a.PatientId);
            e.HasIndex(a => a.PatientId);
            e.HasIndex(a => a.State);
        });

        modelBuilder.Entity<CancelledAppointment>(e =>
        {
            e.HasOne(c => c.Slot).WithMany().HasForeignKey(c => c.SlotId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Patient).WithMany().HasForeignKey(c => c.PatientId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(c => c.AppointmentId).IsUnique();
            e.HasIndex(c => c.PatientId);
            e.HasIndex(c => c.SlotId);
        });

        modelBuilder.Entity<Patient>(e =>
        {
            e.Property(p => p.Email).HasMaxLength(200).IsRequired();
            e.HasIndex(p => p.Email).IsUnique();
            e.Property(p => p.MedicalId).HasMaxLength(50).IsRequired();
            e.HasIndex(p => p.MedicalId).IsUnique();
            e.Property(p => p.PasswordHash).HasMaxLength(256).IsRequired();
        });
    }
}

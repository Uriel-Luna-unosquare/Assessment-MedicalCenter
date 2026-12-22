using Microsoft.EntityFrameworkCore;
using MedicalCenter.Api.Entities;
using BCrypt.Net;

namespace MedicalCenter.Api.Data;

public static class SeedData
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.MigrateAsync();

        if (await db.Specialties.AnyAsync()) return;

        var specialties = new[]
        {
            new Specialty { Name = "Cardiology" },
            new Specialty { Name = "Dermatology" },
            new Specialty { Name = "Pediatrics" }
        };
        await db.Specialties.AddRangeAsync(specialties);
        await db.SaveChangesAsync();

        var specialists = new[]
        {
            new Specialist { Name = "Dr. Ana Ruiz", SpecialtyId = specialties[0].Id, Shift = "Morning", WorkingDays = "Monday,Tuesday,Wednesday,Thursday,Friday,Saturday", IsSundayEmergency = false },
            new Specialist { Name = "Dr. Carlos Mendez", SpecialtyId = specialties[0].Id, Shift = "Afternoon", WorkingDays = "Monday,Tuesday,Wednesday,Thursday,Friday,Saturday", IsSundayEmergency = true },
            new Specialist { Name = "Dr. Elena Petrov", SpecialtyId = specialties[1].Id, Shift = "Morning", WorkingDays = "Monday,Tuesday,Wednesday,Thursday,Friday,Saturday", IsSundayEmergency = false },
            new Specialist { Name = "Dr. Robert Kim", SpecialtyId = specialties[1].Id, Shift = "Afternoon", WorkingDays = "Monday,Tuesday,Wednesday,Thursday,Friday,Saturday", IsSundayEmergency = false },
            new Specialist { Name = "Dr. Sofia Lopez", SpecialtyId = specialties[2].Id, Shift = "Morning", WorkingDays = "Monday,Tuesday,Wednesday,Thursday,Friday,Saturday", IsSundayEmergency = true },
            new Specialist { Name = "Dr. James Wilson", SpecialtyId = specialties[2].Id, Shift = "Afternoon", WorkingDays = "Monday,Tuesday,Wednesday,Thursday,Friday,Saturday", IsSundayEmergency = false }
        };
        await db.Specialists.AddRangeAsync(specialists);
        await db.SaveChangesAsync();

        var patients = new[]
        {
            new Patient
            {
                Name = "Maria Gonzalez",
                Email = "maria@example.com",
                MedicalId = "MED-1001",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password123!")
            },
            new Patient
            {
                Name = "Luis Fernandez",
                Email = "luis@example.com",
                MedicalId = "MED-1002",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password123!")
            },
            new Patient
            {
                Name = "Carmen Vega",
                Email = "carmen@example.com",
                MedicalId = "MED-1003",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Password123!")
            }
        };
        await db.Patients.AddRangeAsync(patients);
        await db.SaveChangesAsync();

        var startDate = DateTime.UtcNow.Date;
        var slots = new List<Slot>();
        foreach (var specialist in specialists)
        {
            var workingDays = specialist.WorkingDays.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var shiftStart = specialist.Shift == "Morning" ? 8 : 13;
            var shiftEnd = specialist.Shift == "Morning" ? 13 : 19;

            for (int week = 0; week < 2; week++)
            {
                for (int dayOffset = 0; dayOffset < 7; dayOffset++)
                {
                    var date = startDate.AddDays(dayOffset + week * 7);
                    var dayName = date.DayOfWeek.ToString();
                    if (!workingDays.Contains(dayName)) continue;

                    for (int hour = shiftStart; hour < shiftEnd; hour++)
                    {
                        slots.Add(new Slot
                        {
                            SpecialistId = specialist.Id,
                            StartUtc = new DateTime(date.Year, date.Month, date.Day, hour, 0, 0, DateTimeKind.Utc),
                            IsBooked = false
                        });
                    }
                }
            }
        }
        await db.Slots.AddRangeAsync(slots);
        await db.SaveChangesAsync();
    }
}

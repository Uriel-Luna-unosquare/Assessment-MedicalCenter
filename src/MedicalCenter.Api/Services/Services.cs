using MedicalCenter.Api.Data;
using MedicalCenter.Api.DTOs;
using MedicalCenter.Api.Entities;
using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Security.Claims;

namespace MedicalCenter.Api.Services;

public interface IPatientAuthService
{
    Task<Patient?> ValidateCredentials(string email, string password);
    ClaimsPrincipal CreatePrincipal(Patient patient);
}

public class PatientAuthService : IPatientAuthService
{
    private readonly AppDbContext _db;

    public PatientAuthService(AppDbContext db) => _db = db;

    public Task<Patient?> ValidateCredentials(string email, string password)
    {
        var patient = _db.Patients.FirstOrDefault(p => p.Email == email);
        if (patient == null) return Task.FromResult<Patient?>(null);
        var valid = BCrypt.Net.BCrypt.Verify(password, patient.PasswordHash);
        return Task.FromResult(valid ? patient : (Patient?)null);
    }

    public ClaimsPrincipal CreatePrincipal(Patient patient)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, patient.Id.ToString()),
            new Claim(ClaimTypes.Email, patient.Email),
            new Claim(ClaimTypes.Name, patient.Email)
        };
        var identity = new ClaimsIdentity(claims, "Cookie");
        return new ClaimsPrincipal(identity);
    }
}

public interface ISlotService
{
    Task<SlotsSearchResponse> SearchAsync(SlotsSearchRequest request, int? currentPatientId = null);
}

public class SlotService : ISlotService
{
    private readonly AppDbContext _db;

    public SlotService(AppDbContext db) => _db = db;

    public async Task<SlotsSearchResponse> SearchAsync(SlotsSearchRequest request, int? currentPatientId = null)
    {
        var now = DateTime.UtcNow;
        var query = _db.Slots
            .Include(s => s.Specialist).ThenInclude(sp => sp.Specialty)
            .Include(s => s.Appointment)
            .Where(s => s.StartUtc > now);

        if (request.SpecialtyId.HasValue)
            query = query.Where(s => s.Specialist.SpecialtyId == request.SpecialtyId.Value);

        if (request.SpecialistId.HasValue)
            query = query.Where(s => s.SpecialistId == request.SpecialistId.Value);

        if (!string.IsNullOrEmpty(request.Booked))
        {
            var booked = request.Booked.ToLowerInvariant();
            if (booked == "unbooked" || booked == "all")
                query = query.Where(s => !s.IsBooked);
            else if (booked == "booked")
                query = query.Where(s => s.IsBooked && s.Appointment != null && s.Appointment.PatientId == currentPatientId);
        }
        else
        {
            query = query.Where(s => !s.IsBooked);
        }

        if (request.Date.HasValue)
        {
            var date = request.Date.Value.Date;
            query = query.Where(s => s.StartUtc >= date && s.StartUtc < date.AddDays(1));
        }

        var total = await query.CountAsync();
        var slots = await query
            .OrderBy(s => s.StartUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(s => new SlotDto
            {
                Id = s.Id,
                SpecialistId = s.SpecialistId,
                SpecialistName = s.Specialist.Name,
                SpecialtyName = s.Specialist.Specialty.Name,
                StartUtc = s.StartUtc,
                IsBooked = s.IsBooked && s.Appointment != null && s.Appointment.PatientId == currentPatientId
            })
            .ToListAsync();

        return new SlotsSearchResponse
        {
            Slots = slots,
            TotalCount = total,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }
}

public interface IBookingService
{
    Task<(bool Success, AppointmentDto? Appointment, string? Error)> BookAsync(int patientId, int slotId);
    Task<(bool Success, string? Error)> CancelAsync(int patientId, int appointmentId);
    Task<DashboardResponse> GetDashboardAsync(int patientId);
}

public class BookingService : IBookingService
{
    private readonly AppDbContext _db;

    public BookingService(AppDbContext db) => _db = db;

    public async Task<(bool Success, AppointmentDto? Appointment, string? Error)> BookAsync(int patientId, int slotId)
    {
        var slot = await _db.Slots
            .Include(s => s.Specialist).ThenInclude(sp => sp.Specialty)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot == null) return (false, null, "Slot not found.");
        if (slot.IsBooked || slot.StartUtc <= DateTime.UtcNow)
            return (false, null, "Slot is no longer available.");

        var appointment = new Appointment
        {
            SlotId = slot.Id,
            PatientId = patientId,
            State = AppointmentState.Confirmed,
            BookedAt = DateTime.UtcNow
        };
        slot.IsBooked = true;
        _db.Appointments.Add(appointment);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return (false, null, "Slot is no longer available.");
        }

        var dto = new AppointmentDto
        {
            Id = appointment.Id,
            SlotId = appointment.SlotId,
            StartUtc = slot.StartUtc,
            SpecialistName = slot.Specialist.Name,
            SpecialtyName = slot.Specialist.Specialty.Name,
            State = appointment.State.ToString(),
            BookedAt = appointment.BookedAt
        };
        return (true, dto, null);
    }

    public async Task<(bool Success, string? Error)> CancelAsync(int patientId, int appointmentId)
    {
        var appointment = await _db.Appointments
            .Include(a => a.Slot)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment == null) return (false, "Appointment not found.");
        if (appointment.PatientId != patientId) return (false, "You can only cancel your own appointments.");
        if (appointment.State != AppointmentState.Confirmed)
            return (false, "Only confirmed appointments can be cancelled.");

        var slot = appointment.Slot;

        var cancelled = new CancelledAppointment
        {
            AppointmentId = appointment.Id,
            SlotId = appointment.SlotId,
            PatientId = appointment.PatientId,
            BookedAt = appointment.BookedAt,
            CancelledAt = DateTime.UtcNow
        };

        _db.CancelledAppointments.Add(cancelled);
        _db.Appointments.Remove(appointment);
        if (slot != null) slot.IsBooked = false;

        await _db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<DashboardResponse> GetDashboardAsync(int patientId)
    {
        var now = DateTime.UtcNow;
        var upcoming = await _db.Appointments
            .Include(a => a.Slot).ThenInclude(s => s.Specialist).ThenInclude(sp => sp.Specialty)
            .Where(a => a.PatientId == patientId && a.State == AppointmentState.Confirmed && a.Slot.StartUtc > now)
            .OrderBy(a => a.Slot.StartUtc)
            .Select(a => new AppointmentDto
            {
                Id = a.Id,
                SlotId = a.SlotId,
                StartUtc = a.Slot.StartUtc,
                SpecialistName = a.Slot.Specialist.Name,
                SpecialtyName = a.Slot.Specialist.Specialty.Name,
                State = a.State.ToString(),
                BookedAt = a.BookedAt
            })
            .ToListAsync();

        var cancelled = await _db.CancelledAppointments
            .Include(c => c.Slot).ThenInclude(s => s.Specialist).ThenInclude(sp => sp.Specialty)
            .Where(c => c.PatientId == patientId)
            .OrderByDescending(c => c.CancelledAt)
            .Select(c => new AppointmentDto
            {
                Id = c.AppointmentId,
                SlotId = c.SlotId,
                StartUtc = c.Slot.StartUtc,
                SpecialistName = c.Slot.Specialist.Name,
                SpecialtyName = c.Slot.Specialist.Specialty.Name,
                State = AppointmentState.Cancelled.ToString(),
                BookedAt = c.BookedAt,
                CancelledAt = c.CancelledAt
            })
            .ToListAsync();

        return new DashboardResponse { Upcoming = upcoming, Cancelled = cancelled };
    }
}

using System.Diagnostics;
using MedicalCenter.Api.Data;
using MedicalCenter.Api.DTOs;
using MedicalCenter.Api.Entities;
using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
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

    public async Task<Patient?> ValidateCredentials(string email, string password)
    {
        var patient = await _db.Patients.FirstOrDefaultAsync(p => p.Email == email);
        if (patient is null) return null;
        return BCrypt.Net.BCrypt.Verify(password, patient.PasswordHash) ? patient : null;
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
            .Where(s => s.StartUtc > now)
            .Where(s => !_db.Appointments.Any(a => a.SlotId == s.Id));

        if (request.SpecialtyId.HasValue)
            query = query.Where(s => s.Specialist.SpecialtyId == request.SpecialtyId.Value);

        if (request.SpecialistId.HasValue)
            query = query.Where(s => s.SpecialistId == request.SpecialistId.Value);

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
                StartUtc = s.StartUtc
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
    Task<OperationResult<AppointmentDto>> BookAsync(int patientId, int slotId);
    Task<OperationResult<bool>> CancelAsync(int patientId, int appointmentId);
    Task<DashboardResponse> GetDashboardAsync(int patientId);
}

public class BookingService : IBookingService
{
    private static readonly ActivitySource ActivitySource = new("MedicalCenter.Api");
    private readonly AppDbContext _db;
    private readonly ILogger<BookingService> _logger;

    public BookingService(AppDbContext db, ILogger<BookingService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<OperationResult<AppointmentDto>> BookAsync(int patientId, int slotId)
    {
        using var activity = ActivitySource.StartActivity("booking.create");
        activity?.SetTag("patient.id", patientId);
        activity?.SetTag("slot.id", slotId);
        _logger.LogInformation("Booking started. PatientId={PatientId} SlotId={SlotId}", patientId, slotId);

        var slot = await _db.Slots
            .Include(s => s.Specialist).ThenInclude(sp => sp.Specialty)
            .Include(s => s.Appointment)
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null)
        {
            _logger.LogWarning("Booking rejected: slot not found. PatientId={PatientId} SlotId={SlotId}", patientId, slotId);
            activity?.SetStatus(ActivityStatusCode.Error, "Slot not found");
            return OperationResult<AppointmentDto>.Fail(BookingError.SlotNotFound, "Slot not found.");
        }

        if (slot.Appointment is not null || slot.StartUtc <= DateTime.UtcNow)
        {
            _logger.LogWarning(
                "Booking rejected: slot unavailable. PatientId={PatientId} SlotId={SlotId} StartUtc={StartUtc}",
                patientId, slotId, slot.StartUtc);
            return OperationResult<AppointmentDto>.Fail(BookingError.SlotUnavailable, "Slot is no longer available.");
        }

        var appointment = new Appointment
        {
            SlotId = slot.Id,
            PatientId = patientId,
            State = AppointmentState.Confirmed,
            BookedAt = DateTime.UtcNow
        };
        _db.Appointments.Add(appointment);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Booking failed: concurrent slot update. PatientId={PatientId} SlotId={SlotId}", patientId, slotId);
            activity?.SetStatus(ActivityStatusCode.Error, "Slot unavailable");
            return OperationResult<AppointmentDto>.Fail(BookingError.SlotUnavailable, "Slot is no longer available.");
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
        _logger.LogInformation(
            "Booking confirmed. AppointmentId={AppointmentId} PatientId={PatientId} SlotId={SlotId} StartUtc={StartUtc} Specialist={Specialist} Specialty={Specialty}",
            appointment.Id, patientId, slot.Id, slot.StartUtc, slot.Specialist.Name, slot.Specialist.Specialty.Name);
        activity?.SetTag("appointment.id", appointment.Id);
        return OperationResult<AppointmentDto>.Ok(dto);
    }

    public async Task<OperationResult<bool>> CancelAsync(int patientId, int appointmentId)
    {
        using var activity = ActivitySource.StartActivity("appointment.cancel");
        activity?.SetTag("patient.id", patientId);
        activity?.SetTag("appointment.id", appointmentId);
        _logger.LogInformation("Cancellation started. PatientId={PatientId} AppointmentId={AppointmentId}", patientId, appointmentId);

        var appointment = await _db.Appointments
            .Include(a => a.Slot)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment is null)
        {
            _logger.LogWarning("Cancellation rejected: appointment not found. PatientId={PatientId} AppointmentId={AppointmentId}", patientId, appointmentId);
            activity?.SetStatus(ActivityStatusCode.Error, "Appointment not found");
            return OperationResult<bool>.Fail(BookingError.AppointmentNotFound, "Appointment not found.");
        }
        if (appointment.PatientId != patientId)
        {
            _logger.LogWarning("Cancellation rejected: not owner. PatientId={PatientId} AppointmentId={AppointmentId} OwnerId={OwnerId}", patientId, appointmentId, appointment.PatientId);
            activity?.SetStatus(ActivityStatusCode.Error, "Not owner");
            return OperationResult<bool>.Fail(BookingError.NotOwner, "You can only cancel your own appointments.");
        }
        if (appointment.State != AppointmentState.Confirmed)
        {
            _logger.LogWarning("Cancellation rejected: not confirmed. PatientId={PatientId} AppointmentId={AppointmentId} State={State}", patientId, appointmentId, appointment.State);
            activity?.SetStatus(ActivityStatusCode.Error, "Not confirmed");
            return OperationResult<bool>.Fail(BookingError.NotConfirmed, "Only confirmed appointments can be cancelled.");
        }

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
        if (slot != null) slot.Appointment = null;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Cancellation failed: persistence error. PatientId={PatientId} AppointmentId={AppointmentId}", patientId, appointmentId);
            activity?.SetStatus(ActivityStatusCode.Error, "Persistence error");
            throw;
        }

        _logger.LogInformation(
            "Cancellation completed. AppointmentId={AppointmentId} PatientId={PatientId} SlotId={SlotId} CancelledAt={CancelledAt}",
            appointment.Id, patientId, appointment.SlotId, cancelled.CancelledAt);
        activity?.SetTag("cancelled.at", cancelled.CancelledAt);
        return OperationResult<bool>.Ok(true);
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

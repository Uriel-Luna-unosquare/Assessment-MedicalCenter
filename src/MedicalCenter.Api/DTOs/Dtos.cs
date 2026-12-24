namespace MedicalCenter.Api.DTOs;

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class LoginResponse
{
    public PatientDto Patient { get; set; } = null!;
}

public class MeResponse
{
    public int PatientId { get; set; }
    public string Email { get; set; } = string.Empty;
}

public class MessageResponse
{
    public string Message { get; set; } = string.Empty;
}

public class CsrfTokenResponse
{
    public string Token { get; set; } = string.Empty;
}

public record SpecialtyDto(int Id, string Name);
public record SpecialistDto(int Id, string Name, int SpecialtyId, string SpecialtyName, string Shift);

public class PatientDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string MedicalId { get; set; } = string.Empty;
}

public class SlotDto
{
    public int Id { get; set; }
    public int SpecialistId { get; set; }
    public string SpecialistName { get; set; } = string.Empty;
    public string SpecialtyName { get; set; } = string.Empty;
    public DateTime StartUtc { get; set; }
    public string StartLocal => StartUtc.ToString("yyyy-MM-ddTHH:mm");
    public bool IsBooked { get; set; }
}

public class SlotsSearchRequest
{
    public int? SpecialtyId { get; set; }
    public int? SpecialistId { get; set; }
    public DateTime? Date { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class SlotsSearchResponse
{
    public List<SlotDto> Slots { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

public class BookRequest
{
    public int SlotId { get; set; }
}

public class AppointmentDto
{
    public int Id { get; set; }
    public int SlotId { get; set; }
    public DateTime StartUtc { get; set; }
    public string SpecialistName { get; set; } = string.Empty;
    public string SpecialtyName { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public DateTime BookedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
}

public class DashboardResponse
{
    public List<AppointmentDto> Upcoming { get; set; } = new();
    public List<AppointmentDto> Cancelled { get; set; } = new();
}

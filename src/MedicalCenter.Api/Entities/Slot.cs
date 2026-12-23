namespace MedicalCenter.Api.Entities;

public class Specialty
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ICollection<Specialist> Specialists { get; set; } = new List<Specialist>();
}

public class Specialist
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SpecialtyId { get; set; }
    public Specialty Specialty { get; set; } = null!;
    public string Shift { get; set; } = string.Empty;
    public string WorkingDays { get; set; } = string.Empty;
    public bool IsSundayEmergency { get; set; }
    public ICollection<Slot> Slots { get; set; } = new List<Slot>();
}

public enum AppointmentState
{
    Confirmed = 1,
    Cancelled = 2,
    Completed = 3
}

public class Slot
{
    public int Id { get; set; }
    public int SpecialistId { get; set; }
    public Specialist Specialist { get; set; } = null!;
    public DateTime StartUtc { get; set; }
    public bool IsBooked { get; set; }
    public Appointment? Appointment { get; set; }
}

public class Appointment
{
    public int Id { get; set; }
    public int SlotId { get; set; }
    public Slot Slot { get; set; } = null!;
    public int PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public AppointmentState State { get; set; } = AppointmentState.Confirmed;
    public DateTime BookedAt { get; set; }
}

public class CancelledAppointment
{
    public int Id { get; set; }
    public int AppointmentId { get; set; }
    public int SlotId { get; set; }
    public Slot Slot { get; set; } = null!;
    public int PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public DateTime BookedAt { get; set; }
    public DateTime CancelledAt { get; set; }
}

public class Patient
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string MedicalId { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}

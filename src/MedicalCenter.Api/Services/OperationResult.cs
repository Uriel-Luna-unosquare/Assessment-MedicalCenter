using MedicalCenter.Api.DTOs;

namespace MedicalCenter.Api.Services;

public enum BookingError
{
    SlotNotFound,
    SlotUnavailable,
    AppointmentNotFound,
    NotOwner,
    NotConfirmed
}

public sealed record OperationResult<T>(bool Success, T Value, BookingError? Error, string? Message)
{
    public static OperationResult<T> Ok(T value) => new(true, value, null, null);

    public static OperationResult<T> Fail(BookingError error, string message) => new(false, default!, error, message);
}
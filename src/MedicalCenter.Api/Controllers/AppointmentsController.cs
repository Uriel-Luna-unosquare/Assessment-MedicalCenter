using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MedicalCenter.Api.DTOs;
using MedicalCenter.Api.Filters;
using MedicalCenter.Api.Services;
using System.Security.Claims;

namespace MedicalCenter.Api.Controllers;

[ApiController]
[Route("api/appointments")]
[Authorize]
public class AppointmentsController : ControllerBase
{
    private readonly IBookingService _booking;

    public AppointmentsController(IBookingService booking) => _booking = booking;

    private int CurrentPatientId =>
        int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    [HttpPost]
    [ValidateAntiforgeryToken]
    [ProducesResponseType(typeof(AppointmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDto>> Book([FromBody] BookRequest request)
    {
        var result = await _booking.BookAsync(CurrentPatientId, request.SlotId);
        if (!result.Success) return ProblemFor(result.Error!.Value, result.Message!);
        return Created($"/api/appointments/{result.Value.Id}", result.Value);
    }

    [HttpDelete("{appointmentId:int}")]
    [ValidateAntiforgeryToken]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int appointmentId)
    {
        var result = await _booking.CancelAsync(CurrentPatientId, appointmentId);
        if (!result.Success) return ProblemFor(result.Error!.Value, result.Message!);
        return NoContent();
    }

    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(DashboardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<DashboardResponse>> GetDashboard()
    {
        var dashboard = await _booking.GetDashboardAsync(CurrentPatientId);
        return Ok(dashboard);
    }

    private ObjectResult ProblemFor(BookingError error, string message)
    {
        var (status, title, type) = error switch
        {
            BookingError.SlotNotFound or BookingError.AppointmentNotFound =>
                (StatusCodes.Status404NotFound, "Resource not found", $"https://medical-center.example/errors/{error}"),
            BookingError.NotOwner =>
                (StatusCodes.Status403Forbidden, "Forbidden", $"https://medical-center.example/errors/{error}"),
            _ =>
                (StatusCodes.Status409Conflict, "Conflict", $"https://medical-center.example/errors/{error}")
        };

        return Problem(
            detail: message,
            statusCode: status,
            title: title,
            type: type);
    }
}

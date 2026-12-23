using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MedicalCenter.Api.DTOs;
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
    public async Task<ActionResult<AppointmentDto>> Book([FromBody] BookRequest request)
    {
        var (success, appointment, error) = await _booking.BookAsync(CurrentPatientId, request.SlotId);
        if (!success || appointment is null)
            return Conflict(new { title = error, status = 409 });
        return Created($"/api/appointments/{appointment.Id}", appointment);
    }

    [HttpDelete("{appointmentId:int}")]
    public async Task<IActionResult> Cancel(int appointmentId)
    {
        var (success, error) = await _booking.CancelAsync(CurrentPatientId, appointmentId);
        if (!success)
        {
            var status = error == "Appointment not found." ? 404 : 403;
            return StatusCode(status, new { title = error, status });
        }
        return NoContent();
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardResponse>> GetDashboard()
    {
        var dashboard = await _booking.GetDashboardAsync(CurrentPatientId);
        return Ok(dashboard);
    }
}

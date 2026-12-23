using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using MedicalCenter.Api.DTOs;
using MedicalCenter.Api.Services;
using System.Security.Claims;

namespace MedicalCenter.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IPatientAuthService _auth;

    public AuthController(IPatientAuthService auth) => _auth = auth;

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var patient = await _auth.ValidateCredentials(request.Email, request.Password);
        if (patient == null)
            return Unauthorized(new { title = "Invalid credentials", status = 401 });

        var principal = _auth.CreatePrincipal(patient);
        await HttpContext.SignInAsync(principal);

        return Ok(new LoginResponse
        {
            Patient = new PatientDto
            {
                Id = patient.Id,
                Name = patient.Name,
                Email = patient.Email,
                MedicalId = patient.MedicalId
            }
        });
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return Ok(new MessageResponse { Message = "Signed out" });
    }

    [HttpGet("me")]
    public IActionResult Me()
    {
        if (!User.Identity!.IsAuthenticated) return Unauthorized();
        var patientId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        return Ok(new MeResponse
        {
            PatientId = patientId,
            Email = User.FindFirst(ClaimTypes.Email)!.Value
        });
    }
}

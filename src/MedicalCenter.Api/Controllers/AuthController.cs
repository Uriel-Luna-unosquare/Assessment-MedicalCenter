using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MedicalCenter.Api.DTOs;
using MedicalCenter.Api.Filters;
using MedicalCenter.Api.Services;
using System.Security.Claims;

namespace MedicalCenter.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IPatientAuthService _auth;
    private readonly IAntiforgery _antiforgery;

    public AuthController(IPatientAuthService auth, IAntiforgery antiforgery)
    {
        _auth = auth;
        _antiforgery = antiforgery;
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var patient = await _auth.ValidateCredentials(request.Email, request.Password);
        if (patient == null)
        {
            return Problem(
                detail: "The email or password is incorrect.",
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Invalid credentials",
                type: "https://medical-center.example/errors/invalid-credentials");
        }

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

    [HttpGet("csrf")]
    [ProducesResponseType(typeof(CsrfTokenResponse), StatusCodes.Status200OK)]
    public IActionResult Csrf()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new CsrfTokenResponse { Token = tokens.RequestToken! });
    }

    [HttpPost("logout")]
    [ValidateAntiforgeryToken]
    [ProducesResponseType(typeof(MessageResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return Ok(new MessageResponse { Message = "Signed out" });
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(MeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MeResponse>> Me()
    {
        var patientId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        return Ok(new MeResponse
        {
            PatientId = patientId,
            Email = User.FindFirst(ClaimTypes.Email)!.Value
        });
    }
}

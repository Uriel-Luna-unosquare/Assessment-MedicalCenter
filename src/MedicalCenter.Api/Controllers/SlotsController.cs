using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MedicalCenter.Api.DTOs;
using MedicalCenter.Api.Services;
using MedicalCenter.Api.Entities;
using Microsoft.EntityFrameworkCore;
using MedicalCenter.Api.Data;
using System.Security.Claims;

namespace MedicalCenter.Api.Controllers;

[ApiController]
[Route("api/slots")]
[Authorize]
public class SlotsController : ControllerBase
{
    private readonly ISlotService _slotService;
    private readonly AppDbContext _db;

    public SlotsController(ISlotService slotService, AppDbContext db)
    {
        _slotService = slotService;
        _db = db;
    }

    private int? CurrentPatientId =>
        int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : (int?)null;

    [HttpGet]
    [ProducesResponseType(typeof(SlotsSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SlotsSearchResponse>> Search(
        [FromQuery] string? specialtyId,
        [FromQuery] string? specialistId,
        [FromQuery] string? date,
        [FromQuery] string? booked = "all",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        var response = await _slotService.SearchAsync(new SlotsSearchRequest
        {
            SpecialtyId = int.TryParse(specialtyId, out var s) ? s : (int?)null,
            SpecialistId = int.TryParse(specialistId, out var sp) ? sp : (int?)null,
            Date = DateTime.TryParse(date, out var d) ? d : (DateTime?)null,
            Booked = booked,
            Page = page,
            PageSize = pageSize
        }, CurrentPatientId);
        return Ok(response);
    }

    [HttpGet("specialties")]
    [ProducesResponseType(typeof(List<SpecialtyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<SpecialtyDto>>> GetSpecialties()
    {
        var specialties = await _db.Specialties
            .OrderBy(s => s.Name)
            .Select(s => new SpecialtyDto(s.Id, s.Name))
            .ToListAsync();
        return Ok(specialties);
    }

    [HttpGet("specialists")]
    [ProducesResponseType(typeof(List<SpecialistDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<SpecialistDto>>> GetSpecialists([FromQuery] int? specialtyId)
    {
        var query = _db.Specialists.Include(s => s.Specialty).AsQueryable();
        if (specialtyId.HasValue)
            query = query.Where(s => s.SpecialtyId == specialtyId.Value);

        var specialists = await query
            .OrderBy(s => s.Name)
            .Select(s => new SpecialistDto(s.Id, s.Name, s.SpecialtyId, s.Specialty.Name, s.Shift))
            .ToListAsync();
        return Ok(specialists);
    }
}

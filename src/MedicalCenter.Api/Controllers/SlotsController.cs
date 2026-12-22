using Microsoft.AspNetCore.Mvc;
using MedicalCenter.Api.DTOs;
using MedicalCenter.Api.Services;
using MedicalCenter.Api.Entities;
using Microsoft.EntityFrameworkCore;
using MedicalCenter.Api.Data;

namespace MedicalCenter.Api.Controllers;

[ApiController]
[Route("api/slots")]
public class SlotsController : ControllerBase
{
    private readonly ISlotService _slotService;
    private readonly AppDbContext _db;

    public SlotsController(ISlotService slotService, AppDbContext db)
    {
        _slotService = slotService;
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<SlotsSearchResponse>> Search(
        [FromQuery] int? specialtyId,
        [FromQuery] int? specialistId,
        [FromQuery] DateTime? date,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        var response = await _slotService.SearchAsync(new SlotsSearchRequest
        {
            SpecialtyId = specialtyId,
            SpecialistId = specialistId,
            Date = date,
            Page = page,
            PageSize = pageSize
        });
        return Ok(response);
    }

    [HttpGet("specialties")]
    public async Task<ActionResult<List<SpecialtyDto>>> GetSpecialties()
    {
        var specialties = await _db.Specialties
            .OrderBy(s => s.Name)
            .Select(s => new SpecialtyDto(s.Id, s.Name))
            .ToListAsync();
        return Ok(specialties);
    }

    [HttpGet("specialists")]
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

public record SpecialtyDto(int Id, string Name);
public record SpecialistDto(int Id, string Name, int SpecialtyId, string SpecialtyName, string Shift);

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TermBook.API.Data;
using TermBook.API.DTOs;
using TermBook.API.Models;

namespace TermBook.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ServicesController : ControllerBase
{
    private readonly AppDbContext _db;

    public ServicesController(AppDbContext db) => _db = db;

    // GET api/services
    /// <summary>Tüm hizmetleri listeler.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ServiceDto>>> GetAll()
    {
        var services = await _db.Services
            .Select(s => new ServiceDto(s.Id, s.Name, s.DurationMinutes, s.Price))
            .ToListAsync();

        return Ok(services);
    }

    // GET api/services/{id}
    /// <summary>Tek bir hizmeti ID ile getirir.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ServiceDto>> GetById(int id)
    {
        var s = await _db.Services.FindAsync(id);
        if (s is null) return NotFound();

        return Ok(new ServiceDto(s.Id, s.Name, s.DurationMinutes, s.Price));
    }

    // POST api/services
    /// <summary>Yeni bir hizmet ekler.</summary>
    [HttpPost]
    public async Task<ActionResult<ServiceDto>> Create(ServiceCreateDto dto)
    {
        if (ValidateService(dto.Name, dto.DurationMinutes, dto.Price) is { } error)
            return BadRequest(error);

        var service = new Service
        {
            Name            = dto.Name.Trim(),
            DurationMinutes = dto.DurationMinutes,
            Price           = dto.Price
        };

        _db.Services.Add(service);
        await _db.SaveChangesAsync();

        var result = new ServiceDto(service.Id, service.Name, service.DurationMinutes, service.Price);
        return CreatedAtAction(nameof(GetById), new { id = service.Id }, result);
    }

    // PUT api/services/{id}
    /// <summary>Mevcut hizmetin adını, süresini veya fiyatını günceller.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ServiceDto>> Update(int id, ServiceUpdateDto dto)
    {
        if (ValidateService(dto.Name, dto.DurationMinutes, dto.Price) is { } error)
            return BadRequest(error);

        var service = await _db.Services.FindAsync(id);
        if (service is null) return NotFound();

        service.Name            = dto.Name.Trim();
        service.DurationMinutes = dto.DurationMinutes;
        service.Price           = dto.Price;

        await _db.SaveChangesAsync();

        return Ok(new ServiceDto(service.Id, service.Name, service.DurationMinutes, service.Price));
    }

    private static string? ValidateService(string name, int durationMinutes, decimal price)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Hizmet adı boş olamaz.";
        if (durationMinutes <= 0)
            return "Hizmet süresi 0'dan büyük olmalıdır.";
        if (price < 0)
            return "Fiyat negatif olamaz.";
        return null;
    }

    // DELETE api/services/{id}
    /// <summary>
    /// Hizmeti siler. Aktif randevusu olan hizmet silinemez.
    /// </summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var service = await _db.Services.FindAsync(id);
        if (service is null) return NotFound();

        bool hasActiveAppointments = await _db.Appointments
            .AnyAsync(a => a.ServiceId == id
                        && a.Status != AppointmentStatus.Cancelled
                        && a.Status != AppointmentStatus.Completed);

        if (hasActiveAppointments)
            return Conflict("Bu hizmete bağlı aktif randevular var. Önce iptal edin.");

        _db.Services.Remove(service);
        await _db.SaveChangesAsync();

        return NoContent();
    }
}


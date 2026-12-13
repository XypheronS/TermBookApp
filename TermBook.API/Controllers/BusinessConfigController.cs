using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TermBook.API.Data;
using TermBook.API.DTOs;
using TermBook.API.Models;

namespace TermBook.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BusinessConfigController : ControllerBase
{
    private readonly AppDbContext _db;

    public BusinessConfigController(AppDbContext db) => _db = db;

    // GET api/businessconfig
    /// <summary>İşletmenin çalışma saatlerini ve genel ayarlarını döndürür.</summary>
    [HttpGet]
    public async Task<ActionResult<BusinessConfigDto>> Get(CancellationToken ct)
    {
        var config = await _db.BusinessConfigs.AsNoTracking().FirstOrDefaultAsync(ct);
        if (config is null) return NotFound("İşletme ayarları bulunamadı.");

        return Ok(ToDto(config));
    }

    // PUT api/businessconfig
    /// <summary>İşletme adını, açılış/kapanış saatlerini ve slot aralığını günceller.</summary>
    [HttpPut]
    public async Task<ActionResult<BusinessConfigDto>> Update(BusinessConfigUpdateDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.BusinessName))
            return BadRequest("İşletme adı boş olamaz.");

        if (dto.OpeningTime < TimeSpan.Zero || dto.ClosingTime > TimeSpan.FromHours(24) || dto.OpeningTime >= dto.ClosingTime)
            return BadRequest("Açılış saati kapanış saatinden önce olmalıdır (00:00 - 24:00).");

        if (dto.SlotIntervalMinutes is < 5 or > 120)
            return BadRequest("Slot aralığı 5 ile 120 dakika arasında olmalıdır.");

        var config = await _db.BusinessConfigs.FirstOrDefaultAsync(ct);
        if (config is null)
        {
            config = new BusinessConfig();
            _db.BusinessConfigs.Add(config);
        }

        config.BusinessName        = dto.BusinessName.Trim();
        config.OpeningTime         = dto.OpeningTime;
        config.ClosingTime         = dto.ClosingTime;
        config.SlotIntervalMinutes = dto.SlotIntervalMinutes;

        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(config));
    }

    private static BusinessConfigDto ToDto(BusinessConfig b) => new(
        b.Id,
        b.BusinessName,
        b.OpeningTime,
        b.ClosingTime,
        b.SlotIntervalMinutes
    );
}

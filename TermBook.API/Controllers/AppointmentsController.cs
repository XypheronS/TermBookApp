using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TermBook.API.Data;
using TermBook.API.DTOs;
using TermBook.API.Models;
using TermBook.API.Services;

namespace TermBook.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AppointmentsController : ControllerBase
{
    private readonly AppDbContext        _db;
    private readonly IAvailabilityService _availability;

    public AppointmentsController(AppDbContext db, IAvailabilityService availability)
    {
        _db           = db;
        _availability = availability;
    }

    // GET api/appointments/available?date=2024-06-15&serviceId=1
    /// <summary>
    /// Belirtilen tarih ve hizmet için müsait saat dilimlerini döndürür.
    /// </summary>
    [HttpGet("available")]
    public async Task<ActionResult<IEnumerable<AvailableSlotDto>>> GetAvailableSlots(
        [FromQuery] DateOnly date,
        [FromQuery] int      serviceId)
    {
        try
        {
            var slots = await _availability.GetAvailableSlotsAsync(date, serviceId);
            return Ok(slots);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return StatusCode(500, ex.Message);
        }
    }

    // GET api/appointments
    /// <summary>Tüm randevuları listeler (opsiyonel tarih filtresi).</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<AppointmentDto>>> GetAll(
        [FromQuery] DateOnly? date = null)
    {
        var query = _db.Appointments.Include(a => a.Service).AsQueryable();

        if (date.HasValue)
        {
            var dayStart = date.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var dayEnd   = date.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            query = query.Where(a => a.StartTime >= dayStart && a.StartTime <= dayEnd);
        }

        var result = await query
            .OrderBy(a => a.StartTime)
            .Select(a => ToDto(a))
            .ToListAsync();

        return Ok(result);
    }

    // GET api/appointments/{id}
    /// <summary>Tek randevuyu ID ile getirir.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<AppointmentDto>> GetById(int id)
    {
        var a = await _db.Appointments
            .Include(x => x.Service)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (a is null) return NotFound();
        return Ok(ToDto(a));
    }

    // POST api/appointments
    /// <summary>
    /// Yeni randevu oluşturur.
    /// Çakışma kontrolü yapılır; müsait değilse 409 döner.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<AppointmentDto>> Create(AppointmentCreateDto dto)
    {
        // 1. Hizmeti bul
        var service = await _db.Services.FindAsync(dto.ServiceId);
        if (service is null)
            return NotFound($"Hizmet bulunamadı: {dto.ServiceId}");

        // 2. Bitiş saatini hesapla
        var endTime = dto.StartTime.AddMinutes(service.DurationMinutes);

        // 3. Çakışma kontrolü
        bool hasConflict = await _db.Appointments.AnyAsync(a =>
            a.Status != AppointmentStatus.Cancelled &&
            a.StartTime < endTime &&
            a.EndTime   > dto.StartTime);

        if (hasConflict)
            return Conflict("Seçilen saat dolu. Lütfen başka bir saat seçin.");

        // 4. İşletme saatleri içinde mi?
        var config = await _db.BusinessConfigs.FirstOrDefaultAsync();
        if (config is not null)
        {
            var startTimeOfDay = dto.StartTime.TimeOfDay;
            if (startTimeOfDay < config.OpeningTime || endTime.TimeOfDay > config.ClosingTime)
                return BadRequest("Randevu işletme çalışma saatleri dışında.");
        }

        // 5. Kaydet
        var appointment = new Appointment
        {
            CustomerName  = dto.CustomerName.Trim(),
            CustomerPhone = dto.CustomerPhone.Trim(),
            ServiceId     = dto.ServiceId,
            StartTime     = dto.StartTime,
            EndTime       = endTime,
            Status        = AppointmentStatus.Pending
        };

        _db.Appointments.Add(appointment);
        await _db.SaveChangesAsync();

        // Service navigation'ını yükle
        await _db.Entry(appointment).Reference(a => a.Service).LoadAsync();

        return CreatedAtAction(nameof(GetById), new { id = appointment.Id }, ToDto(appointment));
    }

    // PATCH api/appointments/{id}/cancel
    /// <summary>Randevuyu iptal eder.</summary>
    [HttpPatch("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        var appointment = await _db.Appointments.FindAsync(id);
        if (appointment is null) return NotFound();

        if (appointment.Status == AppointmentStatus.Cancelled)
            return BadRequest("Randevu zaten iptal edilmiş.");

        if (appointment.Status == AppointmentStatus.Completed)
            return BadRequest("Tamamlanmış randevu iptal edilemez.");

        appointment.Status = AppointmentStatus.Cancelled;
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // PATCH api/appointments/{id}/confirm
    /// <summary>Randevuyu onaylar.</summary>
    [HttpPatch("{id:int}/confirm")]
    public async Task<IActionResult> Confirm(int id)
    {
        var appointment = await _db.Appointments.FindAsync(id);
        if (appointment is null) return NotFound();

        if (appointment.Status != AppointmentStatus.Pending)
            return BadRequest($"Sadece 'Pending' durumundaki randevular onaylanabilir. Mevcut durum: {appointment.Status}");

        appointment.Status = AppointmentStatus.Confirmed;
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // ── Yardımcı ─────────────────────────────────────────────────────────────

    private static AppointmentDto ToDto(Appointment a) => new(
        a.Id,
        a.CustomerName,
        a.CustomerPhone,
        a.ServiceId,
        a.Service?.Name ?? string.Empty,
        a.StartTime,
        a.EndTime,
        a.Status.ToString()
    );
}


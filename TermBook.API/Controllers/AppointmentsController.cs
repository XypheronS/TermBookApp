using System.Data;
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
    private readonly AppDbContext         _db;
    private readonly IAvailabilityService _availability;

    // Aynı anda gelen randevu isteklerini sıraya alarak Race Condition'ı önler
    private static readonly SemaphoreSlim _bookingLock = new(1, 1);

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

    // GET api/appointments/schedule?date=2026-12-15&serviceId=1
    /// <summary>
    /// Belirtilen tarih ve hizmet için tüm çalışma saatlerini (müsait + dolu) döndürür.
    /// </summary>
    [HttpGet("schedule")]
    public async Task<ActionResult<IEnumerable<DaySlotStatusDto>>> GetDaySchedule(
        [FromQuery] DateOnly date,
        [FromQuery] int      serviceId,
        CancellationToken    ct)
    {
        try
        {
            var schedule = await _availability.GetDayScheduleAsync(date, serviceId, ct);
            return Ok(schedule);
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
    /// Geçmiş tarih, mesai dışı saat ve eşzamanlı çakışma (Race Condition) kontrollerini uygular.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<AppointmentDto>> Create(AppointmentCreateDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.CustomerName) || string.IsNullOrWhiteSpace(dto.CustomerPhone))
            return BadRequest("Müşteri adı ve telefon numarası zorunludur.");

        // 1. Hizmeti bul
        var service = await _db.Services.FindAsync(new object[] { dto.ServiceId }, ct);
        if (service is null)
            return NotFound($"Hizmet bulunamadı: {dto.ServiceId}");

        // Saat bilgisini normalize et (salon duvar saati UTC-kind olarak saklanır)
        var startTime = DateTime.SpecifyKind(dto.StartTime, DateTimeKind.Utc);
        var endTime   = startTime.AddMinutes(service.DurationMinutes);

        // 2. Geçmiş tarih/saat kontrolü
        var salonNow = AvailabilityService.GetSalonNowAsUtcWallClock();
        if (startTime <= salonNow)
            return BadRequest("Geçmiş bir tarih veya saate randevu alınamaz.");

        // 3. Mesai saatleri kontrolü (gün taşması dahil)
        var config      = await _db.BusinessConfigs.FirstOrDefaultAsync(ct);
        var openingTime = config?.OpeningTime ?? new TimeSpan(9, 0, 0);
        var closingTime = config?.ClosingTime ?? new TimeSpan(19, 0, 0);

        if (startTime.TimeOfDay < openingTime ||
            endTime.Date != startTime.Date    ||
            endTime.TimeOfDay > closingTime)
        {
            return BadRequest(
                $"Randevu işletme çalışma saatleri ({openingTime:hh\\:mm} - {closingTime:hh\\:mm}) dışında.");
        }

        // 4. Race Condition kilidi + Serializable Transaction altında çakışma kontrolü ve kayıt
        await _bookingLock.WaitAsync(ct);
        try
        {
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            bool hasConflict = await _db.Appointments.AnyAsync(a =>
                a.Status != AppointmentStatus.Cancelled &&
                a.StartTime < endTime &&
                a.EndTime   > startTime, ct);

            if (hasConflict)
                return Conflict("Seçilen saat dolu veya az önce başka bir müşteri tarafından alındı. Lütfen başka bir saat seçin.");

            var normalizedPhone = CustomersController.NormalizePhone(dto.CustomerPhone);
            Customer? customer  = null;

            if (dto.TelegramChatId is > 0)
            {
                customer = await _db.Customers
                    .FirstOrDefaultAsync(c => c.TelegramChatId == dto.TelegramChatId.Value, ct);
            }

            if (customer is null && normalizedPhone.Length >= 7)
            {
                var candidates = await _db.Customers.ToListAsync(ct);
                customer = candidates.FirstOrDefault(c =>
                    CustomersController.NormalizePhone(c.Phone) == normalizedPhone);
            }

            if (customer is null)
            {
                customer = new Customer
                {
                    TelegramChatId = dto.TelegramChatId is > 0 ? dto.TelegramChatId : null,
                    FullName       = dto.CustomerName.Trim(),
                    Phone          = dto.CustomerPhone.Trim()
                };
                _db.Customers.Add(customer);
            }
            else
            {
                if (dto.TelegramChatId is > 0 && customer.TelegramChatId is null)
                    customer.TelegramChatId = dto.TelegramChatId.Value;

                customer.FullName = dto.CustomerName.Trim();
                customer.Phone    = dto.CustomerPhone.Trim();
            }

            var appointment = new Appointment
            {
                CustomerName  = dto.CustomerName.Trim(),
                CustomerPhone = dto.CustomerPhone.Trim(),
                ServiceId     = dto.ServiceId,
                Customer      = customer,
                StartTime     = startTime,
                EndTime       = endTime,
                Status        = AppointmentStatus.Pending
            };

            _db.Appointments.Add(appointment);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            // Service navigation'ını yükle
            await _db.Entry(appointment).Reference(a => a.Service).LoadAsync(ct);

            return CreatedAtAction(nameof(GetById), new { id = appointment.Id }, ToDto(appointment));
        }
        finally
        {
            _bookingLock.Release();
        }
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


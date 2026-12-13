using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TermBook.API.Data;
using TermBook.API.DTOs;
using TermBook.API.Models;

namespace TermBook.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CustomersController : ControllerBase
{
    private readonly AppDbContext _db;

    public CustomersController(AppDbContext db) => _db = db;

    // GET api/customers
    /// <summary>Kayıtlı tüm müşterileri isim sırasıyla listeler.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CustomerDto>>> GetAll(CancellationToken ct)
    {
        var list = await _db.Customers
            .AsNoTracking()
            .OrderBy(c => c.FullName)
            .Select(c => ToDto(c))
            .ToListAsync(ct);

        return Ok(list);
    }

    // GET api/customers/by-chat/{chatId}
    /// <summary>Telegram Chat ID'ye göre kayıtlı müşteriyi döndürür.</summary>
    [HttpGet("by-chat/{chatId:long}")]
    public async Task<ActionResult<CustomerDto>> GetByChatId(long chatId, CancellationToken ct)
    {
        var c = await _db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TelegramChatId == chatId, ct);

        if (c is null) return NotFound();

        return Ok(ToDto(c));
    }

    // GET api/customers/by-chat/{chatId}/appointments?activeOnly=true
    /// <summary>Kayıtlı Telegram müşterisinin randevularını döndürür.</summary>
    [HttpGet("by-chat/{chatId:long}/appointments")]
    public async Task<ActionResult<IEnumerable<AppointmentDto>>> GetAppointmentsByChatId(
        long chatId,
        [FromQuery] bool activeOnly = true,
        CancellationToken ct = default)
    {
        var customer = await _db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TelegramChatId == chatId, ct);

        if (customer is null)
            return Ok(Array.Empty<AppointmentDto>());

        var normalizedPhone = NormalizePhone(customer.Phone);

        var candidates = await _db.Appointments
            .AsNoTracking()
            .Include(a => a.Service)
            .Where(a => !activeOnly || (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Confirmed))
            .OrderBy(a => a.StartTime)
            .ToListAsync(ct);

        var result = candidates
            .Where(a => a.CustomerId == customer.Id ||
                        (normalizedPhone.Length >= 7 && NormalizePhone(a.CustomerPhone) == normalizedPhone))
            .Select(a => new AppointmentDto(
                a.Id,
                a.CustomerName,
                a.CustomerPhone,
                a.ServiceId,
                a.Service?.Name ?? string.Empty,
                a.StartTime,
                a.EndTime,
                a.Status.ToString()))
            .ToList();

        return Ok(result);
    }

    // PUT api/customers/upsert
    /// <summary>Telegram Chat ID veya telefon numarasına göre müşteri bilgisi oluşturur veya günceller.</summary>
    [HttpPut("upsert")]
    public async Task<ActionResult<CustomerDto>> Upsert(CustomerUpsertDto dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.FullName) || string.IsNullOrWhiteSpace(dto.Phone))
            return BadRequest("Ad soyad ve telefon zorunludur.");

        var normalizedPhone = NormalizePhone(dto.Phone);
        Customer? customer  = null;

        if (dto.TelegramChatId is > 0)
        {
            customer = await _db.Customers
                .FirstOrDefaultAsync(c => c.TelegramChatId == dto.TelegramChatId.Value, ct);
        }

        if (customer is null && normalizedPhone.Length >= 7)
        {
            var allCustomers = await _db.Customers.ToListAsync(ct);
            customer = allCustomers.FirstOrDefault(c => NormalizePhone(c.Phone) == normalizedPhone);
        }

        if (customer is null)
        {
            customer = new Customer
            {
                TelegramChatId = dto.TelegramChatId is > 0 ? dto.TelegramChatId.Value : null,
                FullName       = dto.FullName.Trim(),
                Phone          = dto.Phone.Trim()
            };
            _db.Customers.Add(customer);
        }
        else
        {
            if (dto.TelegramChatId is > 0 && customer.TelegramChatId is null)
                customer.TelegramChatId = dto.TelegramChatId.Value;

            customer.FullName = dto.FullName.Trim();
            customer.Phone    = dto.Phone.Trim();
        }

        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(customer));
    }

    // DELETE api/customers/{id}
    /// <summary>Kayıtlı müşteriyi siler (geçmiş randevularındaki CustomerId null olur).</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var customer = await _db.Customers.FindAsync(new object[] { id }, ct);
        if (customer is null) return NotFound();

        _db.Customers.Remove(customer);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    internal static string NormalizePhone(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length > 10 ? digits[^10..] : digits;
    }

    private static CustomerDto ToDto(Customer c) => new(
        c.Id,
        c.TelegramChatId,
        c.FullName,
        c.Phone,
        c.CreatedAt
    );
}

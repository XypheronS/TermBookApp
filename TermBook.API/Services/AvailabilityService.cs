using TermBook.API.Data;
using TermBook.API.DTOs;
using TermBook.API.Models;
using Microsoft.EntityFrameworkCore;

namespace TermBook.API.Services;

public interface IAvailabilityService
{
    /// <summary>
    /// Belirtilen tarih ve hizmet için müsait zaman dilimlerini döndürür.
    /// </summary>
    Task<IReadOnlyList<AvailableSlotDto>> GetAvailableSlotsAsync(
        DateOnly date,
        int      serviceId,
        CancellationToken ct = default);

    /// <summary>
    /// Belirtilen tarih ve hizmet için tüm çalışma saatlerini (müsait + dolu) döndürür.
    /// </summary>
    Task<IReadOnlyList<DaySlotStatusDto>> GetDayScheduleAsync(
        DateOnly date,
        int      serviceId,
        CancellationToken ct = default);
}

public class AvailabilityService : IAvailabilityService
{
    private readonly AppDbContext _db;

    public AvailabilityService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<AvailableSlotDto>> GetAvailableSlotsAsync(
        DateOnly date,
        int      serviceId,
        CancellationToken ct = default)
    {
        var schedule = await GetDayScheduleAsync(date, serviceId, ct);
        return schedule
            .Where(s => s.IsAvailable)
            .Select(s => new AvailableSlotDto(s.Start, s.End))
            .ToList();
    }

    public async Task<IReadOnlyList<DaySlotStatusDto>> GetDayScheduleAsync(
        DateOnly date,
        int      serviceId,
        CancellationToken ct = default)
    {
        // 1. İşletme ayarlarını al (ilk kayıt; tek şube varsayımı)
        var config = await _db.BusinessConfigs.FirstOrDefaultAsync(ct)
                    ?? throw new InvalidOperationException("İşletme ayarları bulunamadı.");

        // 2. Hizmeti al → süresini öğren
        var service = await _db.Services.FindAsync(new object[] { serviceId }, ct)
                     ?? throw new KeyNotFoundException($"Hizmet bulunamadı: {serviceId}");

        // 3. O güne temas eden tüm aktif randevuları al (farklı gün/gece taşması dahil)
        var dayStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEnd   = date.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var busySlots = await _db.Appointments
            .Where(a => a.StartTime < dayEnd
                     && a.EndTime   > dayStart
                     && a.Status != AppointmentStatus.Cancelled)
            .Select(a => new { a.StartTime, a.EndTime })
            .ToListAsync(ct);

        // 4. Açılış ve kapanış saatlerini o güne uygula
        var openingDt = dayStart.Add(config.OpeningTime);
        var closingDt = dayStart.Add(config.ClosingTime);
        var duration  = TimeSpan.FromMinutes(service.DurationMinutes);
        var slotStep  = TimeSpan.FromMinutes(config.SlotIntervalMinutes);

        // 5. Slot adaylarını üret; geçmiş saatleri atla, çakışanları dolu işaretle
        var schedule = new List<DaySlotStatusDto>();
        var cursor   = openingDt;
        var salonNow = GetSalonNowAsUtcWallClock();

        while (cursor + duration <= closingDt)
        {
            var slotEnd = cursor + duration;

            if (cursor > salonNow)
            {
                bool isOccupied = busySlots.Any(b =>
                    cursor  < b.EndTime &&
                    slotEnd > b.StartTime);   // çakışma testi

                schedule.Add(new DaySlotStatusDto(cursor, slotEnd, !isOccupied));
            }

            cursor += slotStep;
        }

        return schedule;
    }

    internal static DateTime GetSalonNowAsUtcWallClock()
    {
        DateTime localNow;
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
            localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        }
        catch
        {
            localNow = DateTime.Now;
        }
        return DateTime.SpecifyKind(localNow, DateTimeKind.Utc);
    }
}


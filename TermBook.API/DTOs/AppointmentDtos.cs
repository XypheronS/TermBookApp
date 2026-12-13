namespace TermBook.API.DTOs;

// ── Randevu (Appointment) DTO'ları ────────────────────────────────────────────

/// <summary>Yeni randevu oluşturmak için gelen istek gövdesi</summary>
public record AppointmentCreateDto(
    string   CustomerName,
    string   CustomerPhone,
    int      ServiceId,
    DateTime StartTime,        // UTC olarak beklenir
    long?    TelegramChatId = null
);

/// <summary>Randevu yanıt modeli</summary>
public record AppointmentDto(
    int      Id,
    string   CustomerName,
    string   CustomerPhone,
    int      ServiceId,
    string   ServiceName,
    DateTime StartTime,
    DateTime EndTime,
    string   Status
);

/// <summary>Müsait zaman dilimi</summary>
public record AvailableSlotDto(
    DateTime Start,
    DateTime End
);

/// <summary>Gün içi zaman dilimi ve doluluk durumu (müsait / dolu)</summary>
public record DaySlotStatusDto(
    DateTime Start,
    DateTime End,
    bool     IsAvailable
);


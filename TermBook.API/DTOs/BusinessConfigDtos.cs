namespace TermBook.API.DTOs;

/// <summary>İşletme çalışma saatleri ve genel ayarları yanıt modeli</summary>
public record BusinessConfigDto(
    int      Id,
    string   BusinessName,
    TimeSpan OpeningTime,
    TimeSpan ClosingTime,
    int      SlotIntervalMinutes
);

/// <summary>Çalışma saatlerini ve işletme ayarlarını güncelleme isteği</summary>
public record BusinessConfigUpdateDto(
    string   BusinessName,
    TimeSpan OpeningTime,
    TimeSpan ClosingTime,
    int      SlotIntervalMinutes
);

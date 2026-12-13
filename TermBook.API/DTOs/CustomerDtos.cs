namespace TermBook.API.DTOs;

/// <summary>Kayıtlı Telegram müşterisi yanıt modeli</summary>
public record CustomerDto(
    int      Id,
    long?    TelegramChatId,
    string   FullName,
    string   Phone,
    DateTime CreatedAt
);

/// <summary>Müşteri oluşturma veya güncelleme isteği</summary>
public record CustomerUpsertDto(
    long?  TelegramChatId,
    string FullName,
    string Phone
);

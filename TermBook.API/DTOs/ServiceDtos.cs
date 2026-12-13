namespace TermBook.API.DTOs;

// ── Hizmet (Service) DTO'ları ─────────────────────────────────────────────────

/// <summary>Yeni hizmet oluşturmak için gelen istek gövdesi</summary>
public record ServiceCreateDto(
    string Name,
    int    DurationMinutes,
    decimal Price
);

/// <summary>Mevcut hizmeti güncellemek için gelen istek gövdesi</summary>
public record ServiceUpdateDto(
    string  Name,
    int     DurationMinutes,
    decimal Price
);

/// <summary>Hizmet yanıt modeli</summary>
public record ServiceDto(
    int     Id,
    string  Name,
    int     DurationMinutes,
    decimal Price
);


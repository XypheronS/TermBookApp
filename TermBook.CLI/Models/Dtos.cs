namespace TermBook.CLI.Models;

public record ServiceDto(
    int     Id,
    string  Name,
    int     DurationMinutes,
    decimal Price
);

public record ServiceCreateDto(
    string  Name,
    int     DurationMinutes,
    decimal Price
);

public record ServiceUpdateDto(
    string  Name,
    int     DurationMinutes,
    decimal Price
);

public record BusinessConfigDto(
    int      Id,
    string   BusinessName,
    TimeSpan OpeningTime,
    TimeSpan ClosingTime,
    int      SlotIntervalMinutes
);

public record BusinessConfigUpdateDto(
    string   BusinessName,
    TimeSpan OpeningTime,
    TimeSpan ClosingTime,
    int      SlotIntervalMinutes
);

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

public record AvailableSlotDto(
    DateTime Start,
    DateTime End
);

public record DaySlotStatusDto(
    DateTime Start,
    DateTime End,
    bool     IsAvailable
);

public record CustomerDto(
    int      Id,
    long?    TelegramChatId,
    string   FullName,
    string   Phone,
    DateTime CreatedAt
);

public record CustomerUpsertDto(
    long?  TelegramChatId,
    string FullName,
    string Phone
);

public record AppointmentCreateDto(
    string   CustomerName,
    string   CustomerPhone,
    int      ServiceId,
    DateTime StartTime,
    long?    TelegramChatId = null
);

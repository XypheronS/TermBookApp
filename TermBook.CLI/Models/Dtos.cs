namespace TermBook.CLI.Models;

public record ServiceDto(
    int     Id,
    string  Name,
    int     DurationMinutes,
    decimal Price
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

public record AppointmentCreateDto(
    string   CustomerName,
    string   CustomerPhone,
    int      ServiceId,
    DateTime StartTime
);

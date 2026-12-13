namespace TermBook.Bot.Models;

public record ServiceDto(int Id, string Name, int DurationMinutes, decimal Price);

public record AppointmentDto(
    int      Id,
    string   CustomerName,
    string   CustomerPhone,
    int      ServiceId,
    string   ServiceName,
    DateTime StartTime,
    DateTime EndTime,
    string   Status);

public record AvailableSlotDto(DateTime Start, DateTime End);

public record DaySlotStatusDto(DateTime Start, DateTime End, bool IsAvailable);

public record AppointmentCreateDto(
    string   CustomerName,
    string   CustomerPhone,
    int      ServiceId,
    DateTime StartTime,
    long?    TelegramChatId = null);

public record CustomerDto(
    int      Id,
    long?    TelegramChatId,
    string   FullName,
    string   Phone,
    DateTime CreatedAt);

public record CustomerUpsertDto(
    long?  TelegramChatId,
    string FullName,
    string Phone);

public record SuggestedSlotOption(int ServiceId, string ServiceName, DateTime StartTime, bool IsAvailable = true);

public record AiChatResult(string Text, IReadOnlyList<SuggestedSlotOption>? SuggestedSlots = null);

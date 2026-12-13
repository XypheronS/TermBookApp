using System.Net.Http.Json;
using TermBook.Bot.Models;

namespace TermBook.Bot.Services;

/// <summary>TermBook.API ile HTTP iletişimini yönetir.</summary>
public class TermBookApiClient
{
    private readonly HttpClient _http;

    public TermBookApiClient(HttpClient http) => _http = http;

    public async Task<List<ServiceDto>> GetServicesAsync()
    {
        var result = await _http.GetFromJsonAsync<List<ServiceDto>>("api/services");
        return result ?? new();
    }

    public async Task<List<AvailableSlotDto>> GetAvailableSlotsAsync(DateOnly date, int serviceId)
    {
        var result = await _http.GetFromJsonAsync<List<AvailableSlotDto>>(
            $"api/appointments/available?date={date:yyyy-MM-dd}&serviceId={serviceId}");
        return result ?? new();
    }

    public async Task<List<DaySlotStatusDto>> GetDayScheduleAsync(DateOnly date, int serviceId)
    {
        var result = await _http.GetFromJsonAsync<List<DaySlotStatusDto>>(
            $"api/appointments/schedule?date={date:yyyy-MM-dd}&serviceId={serviceId}");
        return result ?? new();
    }

    public async Task<List<AppointmentDto>> GetAppointmentsAsync(DateOnly? date = null)
    {
        var url = date.HasValue
            ? $"api/appointments?date={date.Value:yyyy-MM-dd}"
            : "api/appointments";
        var result = await _http.GetFromJsonAsync<List<AppointmentDto>>(url);
        return result ?? new();
    }

    public async Task<(bool Success, string Message, AppointmentDto? Data)> CreateAppointmentAsync(
        AppointmentCreateDto dto)
    {
        var response = await _http.PostAsJsonAsync("api/appointments", dto);
        if (response.IsSuccessStatusCode)
        {
            var created = await response.Content.ReadFromJsonAsync<AppointmentDto>();
            return (true, "Randevu başarıyla oluşturuldu! ✅", created);
        }
        var error = await response.Content.ReadAsStringAsync();
        return (false, error, null);
    }

    public async Task<AppointmentDto?> GetAppointmentByIdAsync(int appointmentId)
    {
        var response = await _http.GetAsync($"api/appointments/{appointmentId}");
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<AppointmentDto>();
    }

    public async Task<CustomerDto?> GetCustomerByChatIdAsync(long chatId)
    {
        var response = await _http.GetAsync($"api/customers/by-chat/{chatId}");
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<CustomerDto>();
    }

    public async Task<(bool Success, string Message, CustomerDto? Data)> UpsertCustomerAsync(CustomerUpsertDto dto)
    {
        var response = await _http.PutAsJsonAsync("api/customers/upsert", dto);
        if (response.IsSuccessStatusCode)
        {
            var customer = await response.Content.ReadFromJsonAsync<CustomerDto>();
            return (true, "Müşteri kaydı güncellendi.", customer);
        }
        var error = await response.Content.ReadAsStringAsync();
        return (false, string.IsNullOrWhiteSpace(error) ? $"HTTP {(int)response.StatusCode}" : error, null);
    }

    public async Task<List<AppointmentDto>> GetCustomerAppointmentsAsync(long chatId, bool activeOnly = true)
    {
        var result = await _http.GetFromJsonAsync<List<AppointmentDto>>(
            $"api/customers/by-chat/{chatId}/appointments?activeOnly={activeOnly.ToString().ToLowerInvariant()}");
        return result ?? new();
    }

    public Task<(bool Success, string Message)> CancelAppointmentAsync(int appointmentId) =>
        PatchAppointmentActionAsync(appointmentId, "cancel", "Randevu iptal edildi.");

    public Task<(bool Success, string Message)> ConfirmAppointmentAsync(int appointmentId) =>
        PatchAppointmentActionAsync(appointmentId, "confirm", "Randevu onaylandı.");

    private async Task<(bool Success, string Message)> PatchAppointmentActionAsync(
        int appointmentId,
        string action,
        string successMessage)
    {
        var response = await _http.PatchAsync($"api/appointments/{appointmentId}/{action}", null);
        if (response.IsSuccessStatusCode)
            return (true, successMessage);

        var error = await response.Content.ReadAsStringAsync();
        return (false, string.IsNullOrWhiteSpace(error) ? $"HTTP {(int)response.StatusCode}" : error);
    }
}

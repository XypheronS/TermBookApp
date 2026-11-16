using System.Net.Http.Json;
using TermBook.CLI.Models;

namespace TermBook.CLI.Services;

/// <summary>
/// TermBook API ile tüm HTTP iletişimini yöneten istemci.
/// </summary>
public class ApiClient
{
    private readonly HttpClient _http;

    public ApiClient(HttpClient http) => _http = http;

    // ── Hizmetler ─────────────────────────────────────────────────────────────

    public async Task<List<ServiceDto>> GetServicesAsync()
    {
        var result = await _http.GetFromJsonAsync<List<ServiceDto>>("api/services");
        return result ?? new List<ServiceDto>();
    }

    // ── Randevular ────────────────────────────────────────────────────────────

    public async Task<List<AppointmentDto>> GetAppointmentsAsync(DateOnly? date = null)
    {
        var url = date.HasValue
            ? $"api/appointments?date={date.Value:yyyy-MM-dd}"
            : "api/appointments";

        var result = await _http.GetFromJsonAsync<List<AppointmentDto>>(url);
        return result ?? new List<AppointmentDto>();
    }

    public async Task<List<AvailableSlotDto>> GetAvailableSlotsAsync(DateOnly date, int serviceId)
    {
        var url = $"api/appointments/available?date={date:yyyy-MM-dd}&serviceId={serviceId}";
        var result = await _http.GetFromJsonAsync<List<AvailableSlotDto>>(url);
        return result ?? new List<AvailableSlotDto>();
    }

    public async Task<(bool success, string message, AppointmentDto? data)> CreateAppointmentAsync(
        AppointmentCreateDto dto)
    {
        var response = await _http.PostAsJsonAsync("api/appointments", dto);
        if (response.IsSuccessStatusCode)
        {
            var created = await response.Content.ReadFromJsonAsync<AppointmentDto>();
            return (true, "Randevu oluşturuldu!", created);
        }

        var error = await response.Content.ReadAsStringAsync();
        return (false, error, null);
    }

    public async Task<bool> CancelAppointmentAsync(int id)
    {
        var response = await _http.PatchAsync($"api/appointments/{id}/cancel", null);
        return response.IsSuccessStatusCode;
    }
}

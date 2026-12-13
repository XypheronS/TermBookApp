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

    public async Task<(bool success, string message, ServiceDto? data)> CreateServiceAsync(ServiceCreateDto dto)
    {
        var response = await _http.PostAsJsonAsync("api/services", dto);
        if (response.IsSuccessStatusCode)
        {
            var created = await response.Content.ReadFromJsonAsync<ServiceDto>();
            return (true, "Hizmet eklendi!", created);
        }
        return (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool success, string message, ServiceDto? data)> UpdateServiceAsync(int id, ServiceUpdateDto dto)
    {
        var response = await _http.PutAsJsonAsync($"api/services/{id}", dto);
        if (response.IsSuccessStatusCode)
        {
            var updated = await response.Content.ReadFromJsonAsync<ServiceDto>();
            return (true, "Hizmet güncellendi!", updated);
        }
        return (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool success, string message)> DeleteServiceAsync(int id)
    {
        var response = await _http.DeleteAsync($"api/services/{id}");
        if (response.IsSuccessStatusCode)
            return (true, "Hizmet silindi.");
        return (false, await ReadErrorAsync(response));
    }

    // ── İşletme Ayarları (Mesai) ─────────────────────────────────────────────

    public async Task<BusinessConfigDto?> GetBusinessConfigAsync()
    {
        var response = await _http.GetAsync("api/businessconfig");
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<BusinessConfigDto>();
    }

    public async Task<(bool success, string message, BusinessConfigDto? data)> UpdateBusinessConfigAsync(
        BusinessConfigUpdateDto dto)
    {
        var response = await _http.PutAsJsonAsync("api/businessconfig", dto);
        if (response.IsSuccessStatusCode)
        {
            var updated = await response.Content.ReadFromJsonAsync<BusinessConfigDto>();
            return (true, "Çalışma saatleri güncellendi!", updated);
        }
        return (false, await ReadErrorAsync(response), null);
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        var error = await response.Content.ReadAsStringAsync();
        return string.IsNullOrWhiteSpace(error) ? $"HTTP {(int)response.StatusCode}" : error;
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

    public async Task<List<DaySlotStatusDto>> GetDayScheduleAsync(DateOnly date, int serviceId)
    {
        var url = $"api/appointments/schedule?date={date:yyyy-MM-dd}&serviceId={serviceId}";
        var result = await _http.GetFromJsonAsync<List<DaySlotStatusDto>>(url);
        return result ?? new List<DaySlotStatusDto>();
    }

    // ── Müşteriler ────────────────────────────────────────────────────────────

    public async Task<List<CustomerDto>> GetCustomersAsync()
    {
        var result = await _http.GetFromJsonAsync<List<CustomerDto>>("api/customers");
        return result ?? new List<CustomerDto>();
    }

    public async Task<(bool success, string message, CustomerDto? data)> UpsertCustomerAsync(CustomerUpsertDto dto)
    {
        var response = await _http.PutAsJsonAsync("api/customers/upsert", dto);
        if (response.IsSuccessStatusCode)
        {
            var customer = await response.Content.ReadFromJsonAsync<CustomerDto>();
            return (true, "Müşteri kaydedildi!", customer);
        }
        return (false, await ReadErrorAsync(response), null);
    }

    public async Task<(bool success, string message)> DeleteCustomerAsync(int id)
    {
        var response = await _http.DeleteAsync($"api/customers/{id}");
        if (response.IsSuccessStatusCode)
            return (true, "Müşteri silindi.");
        return (false, await ReadErrorAsync(response));
    }

    public async Task<bool> ConfirmAppointmentAsync(int id)
    {
        var response = await _http.PatchAsync($"api/appointments/{id}/confirm", null);
        return response.IsSuccessStatusCode;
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

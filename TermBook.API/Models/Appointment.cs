namespace TermBook.API.Models;

/// <summary>
/// Bir müşterinin aldığı randevuyu temsil eder.
/// </summary>
public class Appointment
{
    public int Id { get; set; }

    /// <summary>Müşterinin adı soyadı</summary>
    public string CustomerName { get; set; } = string.Empty;

    /// <summary>Müşterinin telefon numarası</summary>
    public string CustomerPhone { get; set; } = string.Empty;

    /// <summary>Alınan hizmetin ID'si</summary>
    public int ServiceId { get; set; }

    /// <summary>Varsa ilişkili müşteri kaydının ID'si</summary>
    public int? CustomerId { get; set; }

    /// <summary>Randevunun başlangıç tarihi ve saati (UTC)</summary>
    public DateTime StartTime { get; set; }

    /// <summary>
    /// Randevunun bitiş tarihi ve saati (UTC).
    /// Genellikle StartTime + Service.DurationMinutes olarak hesaplanır.
    /// </summary>
    public DateTime EndTime { get; set; }

    /// <summary>Randevunun mevcut durumu</summary>
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    // ----- İlişkiler -----

    /// <summary>Alınan hizmet (Navigation Property)</summary>
    public Service? Service { get; set; }

    /// <summary>Kayıtlı müşteri (Navigation Property)</summary>
    public Customer? Customer { get; set; }
}

/// <summary>
/// Randevunun olası durumları
/// </summary>
public enum AppointmentStatus
{
    /// <summary>Onay bekliyor</summary>
    Pending = 0,

    /// <summary>Onaylandı</summary>
    Confirmed = 1,

    /// <summary>Tamamlandı</summary>
    Completed = 2,

    /// <summary>İptal edildi</summary>
    Cancelled = 3
}


namespace TermBook.API.Models;

/// <summary>
/// Telegram üzerinden işlem yapan müşteriyi ve iletişim bilgilerini saklar.
/// </summary>
public class Customer
{
    public int Id { get; set; }

    /// <summary>Müşterinin benzersiz Telegram Chat ID'si (CLI/dükkan kaydında null olabilir)</summary>
    public long? TelegramChatId { get; set; }

    /// <summary>Müşterinin adı soyadı</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>Müşterinin telefon numarası</summary>
    public string Phone { get; set; } = string.Empty;

    /// <summary>Kayıt tarihi (UTC)</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}

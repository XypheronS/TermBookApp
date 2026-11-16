namespace TermBook.API.Models;

/// <summary>
/// İşletmeye ait genel ayarları tutar (tek kayıt kullanımı için tasarlandı).
/// Gelecekte çoklu şube desteği eklenebilir.
/// </summary>
public class BusinessConfig
{
    public int Id { get; set; }

    /// <summary>İşletmenin ticari adı (ör: "Mert Kuaför Salonu")</summary>
    public string BusinessName { get; set; } = string.Empty;

    /// <summary>Günlük açılış saati (ör: 09:00 → TimeSpan(9, 0, 0))</summary>
    public TimeSpan OpeningTime { get; set; }

    /// <summary>Günlük kapanış saati (ör: 20:00 → TimeSpan(20, 0, 0))</summary>
    public TimeSpan ClosingTime { get; set; }

    /// <summary>
    /// Randevu aralığı — dakika cinsinden slot büyüklüğü.
    /// Örn: 15 → her saat başı 4 slot (09:00, 09:15, 09:30, 09:45…)
    /// </summary>
    public int SlotIntervalMinutes { get; set; } = 15;
}


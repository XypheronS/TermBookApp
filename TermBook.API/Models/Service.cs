namespace TermBook.API.Models;

/// <summary>
/// İşletmenin sunduğu hizmeti temsil eder.
/// Örnek: "Saç Kesimi", 30 dakika, 150₺
/// </summary>
public class Service
{
    public int Id { get; set; }

    /// <summary>Hizmetin adı (ör: "Saç Kesimi", "Manikür")</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Hizmetin süresi — dakika cinsinden (ör: 30, 60)</summary>
    public int DurationMinutes { get; set; }

    /// <summary>Hizmetin fiyatı (TL cinsinden)</summary>
    public decimal Price { get; set; }

    // ----- İlişkiler -----

    /// <summary>Bu hizmete ait randevular</summary>
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}


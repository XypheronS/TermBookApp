using Spectre.Console;
using TermBook.CLI.Models;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Adım adım sorular sorarak (her adımda geri dönüş, kayıtlı müşteri seçimi ve dolu saat uyarısıyla) yeni randevu oluşturur.
/// </summary>
public class BookingMenu
{
    private readonly ApiClient _api;
    public BookingMenu(ApiClient api) => _api = api;

    public async Task ShowAsync()
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new Rule("[bold magenta]➕ Hızlı Randevu Ekle[/]").RuleStyle("magenta"));

        List<ServiceDto>  services  = new();
        List<CustomerDto> customers = new();
        await AnsiConsole.Status().StartAsync("Bilgiler yükleniyor...", async _ =>
        {
            services  = await _api.GetServicesAsync();
            customers = await _api.GetCustomersAsync();
        });

        if (!services.Any())
        {
            AnsiConsole.MarkupLine("[red]Hizmet bulunamadı. API çalışıyor mu?[/]");
            MenuHelper.Pause();
            return;
        }

        // — Müşteri seçimi (geri dönülebilir)
        var customerPick = PromptCustomerOrBack(customers);
        if (customerPick is null) return;
        var (name, phone, telegramChatId) = customerPick.Value;

        // — Hizmet seçimi (geri dönülebilir)
        var service = MenuHelper.SelectOrBack(
            "[cyan]Hizmet seç:[/]",
            services,
            s => $"{s.Name}  [grey]{s.DurationMinutes} dk — {s.Price:N2} ₺[/]");
        if (service is null) return;

        // — Tarih seçimi (geri dönülebilir)
        var dateChoice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[cyan]Tarih seç:[/]")
                .AddChoices(
                    $"📅  Bugün ({DateTime.Today:dd.MM.yyyy})",
                    $"📅  Yarın ({DateTime.Today.AddDays(1):dd.MM.yyyy})",
                    "🗓️  Başka Tarih Gir",
                    "🔙  Ana Menüye Dön"
                ));

        if (dateChoice.StartsWith("🔙")) return;

        DateOnly date;
        if (dateChoice.Contains("Bugün"))
            date = DateOnly.FromDateTime(DateTime.Today);
        else if (dateChoice.Contains("Yarın"))
            date = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        else
        {
            var dateStr = AnsiConsole.Ask<string>(
                "[cyan]Tarih[/] [grey](yyyy-MM-dd veya 'geri')[/]:",
                DateTime.Today.AddDays(1).ToString("yyyy-MM-dd"));

            if (dateStr.Trim().Equals("geri", StringComparison.OrdinalIgnoreCase))
                return;

            if (!DateOnly.TryParse(dateStr, out date))
            {
                AnsiConsole.MarkupLine("[red]Geçersiz tarih.[/]");
                MenuHelper.Pause();
                return;
            }
        }

        // — Takvimi (müsait + dolu) çek
        List<DaySlotStatusDto> schedule = new();
        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots2)
            .StartAsync("Müsait ve dolu saatler kontrol ediliyor...", async _ =>
                schedule = await _api.GetDayScheduleAsync(date, service.Id));

        if (!schedule.Any(s => s.IsAvailable))
        {
            AnsiConsole.MarkupLine("[red]Bu tarihte müsait saat yok. Başka bir tarih deneyin.[/]");
            MenuHelper.Pause();
            return;
        }

        DaySlotStatusDto? selectedSlot;
        while (true)
        {
            selectedSlot = MenuHelper.SelectOrBack(
                "[cyan]Saat seç ([green]Müsait[/] / [red]DOLU[/]):[/]",
                schedule,
                s => s.IsAvailable
                    ? $"[green]🟢 {s.Start:HH:mm} – {s.End:HH:mm} (Müsait)[/]"
                    : $"[red]🔴 {s.Start:HH:mm} – {s.End:HH:mm} (DOLU)[/]",
                "🔙  Ana Menüye Dön");

            if (selectedSlot is null) return;

            if (selectedSlot.IsAvailable)
                break;

            AnsiConsole.MarkupLine("[bold red]⛔ Bu saat dolu! Lütfen yeşil müsait saatlerden birini seçin.[/]\n");
        }

        // — Özet ve onay
        AnsiConsole.Write(new Rule("[yellow]Randevu Özeti[/]").RuleStyle("yellow"));
        var summary = new Table().Border(TableBorder.Rounded).HideHeaders()
            .AddColumn("Alan").AddColumn("Değer");
        summary.AddRow("[dim]Müşteri[/]", $"[cyan]{Markup.Escape(name)}[/]");
        summary.AddRow("[dim]Telefon[/]", Markup.Escape(phone));
        summary.AddRow("[dim]Hizmet[/]", $"[green]{Markup.Escape(service.Name)}[/]");
        summary.AddRow("[dim]Tarih/Saat[/]", $"[yellow]{date:dd.MM.yyyy} {selectedSlot.Start:HH:mm} – {selectedSlot.End:HH:mm}[/]");
        AnsiConsole.Write(summary);

        if (!AnsiConsole.Confirm("\nRandevuyu oluştur?"))
        {
            AnsiConsole.MarkupLine("[grey]İptal edildi.[/]");
            MenuHelper.Pause();
            return;
        }

        // — API'ye gönder (yeni müşteri ise API otomatik Customers tablosuna da kaydeder)
        var dto = new AppointmentCreateDto(name, phone, service.Id, selectedSlot.Start, telegramChatId);
        (bool success, string message, AppointmentDto? data) result = (false, "", null);

        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Star)
            .StartAsync("Randevu kaydediliyor...", async _ =>
                result = await _api.CreateAppointmentAsync(dto));

        if (result.success)
            AnsiConsole.MarkupLine($"\n[bold green]✅ {result.message}[/] [dim](ID: {result.data?.Id} — Müşteri profili kaydedildi)[/]");
        else
            AnsiConsole.MarkupLine($"\n[bold red]❌ Hata:[/] {Markup.Escape(result.message)}");

        MenuHelper.Pause();
    }

    private static (string Name, string Phone, long? TelegramChatId)? PromptCustomerOrBack(List<CustomerDto> customers)
    {
        while (true)
        {
            var choices = new List<string>();
            if (customers.Any())
                choices.Add("📋  Kayıtlı Müşteriden Seç");
            choices.Add("➕  Yeni Müşteri Gir (Otomatik Kayıt)");
            choices.Add("🔙  Ana Menüye Dön");

            var mode = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[cyan]Müşteri seçimi:[/]")
                    .AddChoices(choices));

            if (mode.StartsWith("🔙"))
                return null;

            if (mode.StartsWith("📋"))
            {
                var chosen = MenuHelper.SelectOrBack(
                    "[cyan]Kayıtlı müşteriyi seç:[/]",
                    customers,
                    c => $"{c.FullName} — [grey]{c.Phone}[/]" + (c.TelegramChatId.HasValue ? " [cyan](Telegram)[/]" : ""),
                    "🔙  Geri",
                    10);

                if (chosen is null) continue;
                return (chosen.FullName, chosen.Phone, chosen.TelegramChatId);
            }

            var name = AnsiConsole.Ask<string>("[cyan]Müşteri adı soyadı[/] [grey](veya 'geri')[/]:").Trim();
            if (name.Equals("geri", StringComparison.OrdinalIgnoreCase)) continue;

            var phone = AnsiConsole.Ask<string>("[cyan]Telefon numarası:[/]").Trim();
            return (name, phone, null);
        }
    }
}

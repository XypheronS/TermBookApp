using Spectre.Console;
using TermBook.CLI.Models;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Adım adım sorular sorarak yeni randevu oluşturur.
/// </summary>
public class BookingMenu
{
    private readonly ApiClient _api;
    public BookingMenu(ApiClient api) => _api = api;

    public async Task ShowAsync()
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new Rule("[bold magenta]➕ Hızlı Randevu Ekle[/]").RuleStyle("magenta"));

        // Hizmet listesini al
        List<ServiceDto> services = new();
        await AnsiConsole.Status().StartAsync("Hizmetler yükleniyor...", async _ =>
            services = await _api.GetServicesAsync());

        if (!services.Any())
        {
            AnsiConsole.MarkupLine("[red]Hizmet bulunamadı. API çalışıyor mu?[/]");
            Pause(); return;
        }

        // — Müşteri adı
        var name = AnsiConsole.Ask<string>("[cyan]Müşteri adı soyadı:[/]");

        // — Telefon
        var phone = AnsiConsole.Ask<string>("[cyan]Telefon numarası:[/]");

        // — Hizmet seç
        var service = AnsiConsole.Prompt(
            new SelectionPrompt<ServiceDto>()
                .Title("[cyan]Hizmet seç:[/]")
                .UseConverter(s => $"{s.Name}  [grey]{s.DurationMinutes} dk — {s.Price:C2}[/]")
                .AddChoices(services));

        // — Tarih
        var dateStr = AnsiConsole.Ask<string>(
            "[cyan]Tarih[/] [grey](yyyy-MM-dd)[/]:",
            DateTime.Today.ToString("yyyy-MM-dd"));

        if (!DateOnly.TryParse(dateStr, out var date))
        {
            AnsiConsole.MarkupLine("[red]Geçersiz tarih.[/]");
            Pause(); return;
        }

        // — Müsait slotları göster ve seç
        List<AvailableSlotDto> slots = new();
        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Dots2)
            .StartAsync("Müsait saatler hesaplanıyor...", async _ =>
                slots = await _api.GetAvailableSlotsAsync(date, service.Id));

        if (!slots.Any())
        {
            AnsiConsole.MarkupLine("[red]Bu tarihte müsait saat yok. Başka bir tarih deneyin.[/]");
            Pause(); return;
        }

        var selectedSlot = AnsiConsole.Prompt(
            new SelectionPrompt<AvailableSlotDto>()
                .Title("[cyan]Saat seç:[/]")
                .PageSize(12)
                .UseConverter(s => $"[green]{s.Start:HH:mm}[/] – [green]{s.End:HH:mm}[/]")
                .AddChoices(slots));

        // — Özet ve onay
        AnsiConsole.Write(new Rule("[yellow]Randevu Özeti[/]").RuleStyle("yellow"));
        var summary = new Table().Border(TableBorder.Rounded).HideHeaders()
            .AddColumn("Alan").AddColumn("Değer");
        summary.AddRow("[dim]Müşteri[/]", $"[cyan]{name}[/]");
        summary.AddRow("[dim]Telefon[/]", phone);
        summary.AddRow("[dim]Hizmet[/]", $"[green]{service.Name}[/]");
        summary.AddRow("[dim]Tarih/Saat[/]", $"[yellow]{date:dd.MM.yyyy} {selectedSlot.Start:HH:mm} – {selectedSlot.End:HH:mm}[/]");
        AnsiConsole.Write(summary);

        if (!AnsiConsole.Confirm("\nRandevuyu oluştur?"))
        {
            AnsiConsole.MarkupLine("[grey]İptal edildi.[/]");
            Pause(); return;
        }

        // — API'ye gönder
        var dto = new AppointmentCreateDto(name, phone, service.Id, selectedSlot.Start);
        (bool success, string message, AppointmentDto? data) result = (false, "", null);

        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Star)
            .StartAsync("Randevu kaydediliyor...", async _ =>
                result = await _api.CreateAppointmentAsync(dto));

        if (result.success)
            AnsiConsole.MarkupLine($"\n[bold green]✅ {result.message}[/] [dim](ID: {result.data?.Id})[/]");
        else
            AnsiConsole.MarkupLine($"\n[bold red]❌ Hata:[/] {result.message}");

        Pause();
    }

    private static void Pause()
    {
        AnsiConsole.MarkupLine("[grey]Devam etmek için bir tuşa bas...[/]");
        Console.ReadKey(true);
    }
}

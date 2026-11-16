using Spectre.Console;
using TermBook.CLI.Services;

namespace TermBook.CLI.Menus;

/// <summary>
/// Seçilen tarih ve hizmet için müsait saatleri yeşil kutucuklar halinde gösterir.
/// </summary>
public class AvailabilityMenu
{
    private readonly ApiClient _api;
    public AvailabilityMenu(ApiClient api) => _api = api;

    public async Task ShowAsync()
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new Rule("[bold green]🕐 Müsait Saatleri Gör[/]").RuleStyle("green"));

        // Tarih al
        var dateStr = AnsiConsole.Ask<string>(
            "[cyan]Tarih gir[/] [grey](örn: 2026-11-17)[/]:",
            DateTime.Today.AddDays(1).ToString("yyyy-MM-dd"));

        if (!DateOnly.TryParse(dateStr, out var date))
        {
            AnsiConsole.MarkupLine("[red]Geçersiz tarih formatı.[/]");
            Pause(); return;
        }

        // Hizmet seç
        List<TermBook.CLI.Models.ServiceDto> services = new();
        await AnsiConsole.Status().StartAsync("Hizmetler yükleniyor...", async _ =>
            services = await _api.GetServicesAsync());

        if (!services.Any())
        {
            AnsiConsole.MarkupLine("[red]Hizmet bulunamadı.[/]");
            Pause(); return;
        }

        var selectedService = AnsiConsole.Prompt(
            new SelectionPrompt<TermBook.CLI.Models.ServiceDto>()
                .Title("[cyan]Hizmet seç:[/]")
                .UseConverter(s => $"{s.Name} [grey]({s.DurationMinutes} dk — {s.Price:C})[/]")
                .AddChoices(services));

        // Müsait slotları çek
        List<TermBook.CLI.Models.AvailableSlotDto> slots = new();
        await AnsiConsole.Status()
            .Spinner(Spinner.Known.Clock)
            .SpinnerStyle(Style.Parse("green"))
            .StartAsync("Müsait saatler hesaplanıyor...", async _ =>
                slots = await _api.GetAvailableSlotsAsync(date, selectedService.Id));

        AnsiConsole.Write(new Rule(
            $"[bold green]{date:dd MMMM yyyy} — {selectedService.Name}[/]")
            .RuleStyle("green"));

        if (!slots.Any())
        {
            AnsiConsole.MarkupLine("[red]Bu tarihte müsait saat yok.[/]");
            Pause(); return;
        }

        // Yeşil kutucuklar halinde göster (5 sütun)
        var grid = new Grid().AddColumns(5);

        foreach (var slot in slots)
            grid.AddRow(new Panel($"[bold green]{slot.Start:HH:mm}[/]")
                .BorderStyle(Style.Parse("green"))
                .Expand());

        AnsiConsole.Write(grid);
        AnsiConsole.MarkupLine($"\n[dim]Toplam {slots.Count} müsait saat dilimi.[/]");
        Pause();
    }

    private static void Pause()
    {
        AnsiConsole.MarkupLine("[grey]Devam etmek için bir tuşa bas...[/]");
        Console.ReadKey(true);
    }
}
